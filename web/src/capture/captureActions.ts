import { create } from 'zustand'
import { requestBrowser } from '../browser/browserRequests'
import { bridge } from '../bridge/bridge'
import type { BrowserCapture } from '../bridge/browserMessages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { PieceKind } from '../claude/claudeContext'
import { sendExtractToClaudeFrom } from '../claude/claudeSendActions'
import { activeTab, activeWorkspace, folderName, isBrowserPane, panesOf } from '../model/session'
import { BrowserViewport } from '../model/browser'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { drawShapes, markersOf, notesOf, type CaptureShape } from './captureShapes'
import { keepCaptureWithTask } from './taskCaptures'

export interface CaptureDraft {
  paneId: string
  source: string
  image: string
  width: number
  height: number
}

interface CaptureState {
  draft: CaptureDraft | null
  open: (draft: CaptureDraft) => void
  close: () => void
}

export const useCaptureStore = create<CaptureState>()((set) => ({
  draft: null,
  open: (draft) => set({ draft }),
  close: () => set({ draft: null }),
}))

export const captureOpen = (): boolean => useCaptureStore.getState().draft !== null

const REPLY_TIMEOUT_MS = 15_000
const PNG_PREFIX = 'data:image/png;base64,'

const askCapture = <T>(expected: string, send: (request: number) => void): Promise<T> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas répondu à temps pour la capture.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type !== expected && type !== 'capture.failed') {
        return
      }
      clearTimeout(timer)
      stop()
      if (type === 'capture.failed') {
        reject(new Error((message as { message: string }).message))
      } else {
        resolve(message as T)
      }
    })
    send(request)
  })

const loadImage = (source: string): Promise<HTMLImageElement> =>
  new Promise((resolve, reject) => {
    const image = new Image()
    image.onload = () => resolve(image)
    image.onerror = () => reject(new Error('Image de la capture illisible.'))
    image.src = source
  })

export interface CapturePicture {
  image: string
  width: number
  height: number
}

export const cropPicture = async (picture: CapturePicture, box: { x: number; y: number; width: number; height: number }): Promise<CapturePicture> => {
  const whole = await loadImage(picture.image)
  const x = Math.max(0, Math.round(box.x))
  const y = Math.max(0, Math.round(box.y))
  const width = Math.max(1, Math.min(Math.round(box.width), picture.width - x))
  const height = Math.max(1, Math.min(Math.round(box.height), picture.height - y))
  const canvas = document.createElement('canvas')
  canvas.width = width
  canvas.height = height
  canvas.getContext('2d')?.drawImage(whole, x, y, width, height, 0, 0, width, height)
  return { image: canvas.toDataURL('image/png'), width, height }
}

const SETTLE_MS = 150

const takeWindow = async (): Promise<CapturePicture> => {
  await new Promise((resolve) => setTimeout(resolve, SETTLE_MS))
  const taken = await askCapture<{ png: string }>('capture.taken', (request) => bridge.send({ type: 'capture.window', request }))
  const whole = await loadImage(PNG_PREFIX + taken.png)
  return { image: whole.src, width: whole.naturalWidth, height: whole.naturalHeight }
}

const cropToElement = async (picture: CapturePicture, element: Element | null, missing: string): Promise<CapturePicture> => {
  const bounds = element?.getBoundingClientRect()
  if (!bounds) {
    throw new Error(missing)
  }
  const scale = picture.width / window.innerWidth
  return cropPicture(picture, { x: bounds.left * scale, y: bounds.top * scale, width: bounds.width * scale, height: bounds.height * scale })
}

const activePaneId = (): string | null => {
  const session = useSessionStore.getState().session
  const workspace = session ? activeWorkspace(session) : undefined
  return workspace ? activeTab(workspace).active : null
}

export const captureWindow = async (): Promise<void> => {
  const paneId = activePaneId()
  try {
    if (paneId) {
      useCaptureStore.getState().open({ paneId, source: 'la fenêtre de Tily', ...(await takeWindow()) })
    }
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}

export const capturePreview = async (element: Element | null, name: string): Promise<void> => {
  const paneId = activePaneId()
  try {
    if (paneId) {
      const picture = await cropToElement(await takeWindow(), element, 'Aperçu introuvable à l’écran.')
      useCaptureStore.getState().open({ paneId, source: `l’aperçu de ${name}`, ...picture })
    }
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}

const paneOf = (paneId: string) =>
  useSessionStore.getState().session?.workspaces.flatMap((workspace) => workspace.tabs.flatMap((tab) => panesOf(tab.tree))).find((pane) => pane.id === paneId)

export const captureActivePane = (): void => {
  const session = useSessionStore.getState().session
  const workspace = session ? activeWorkspace(session) : undefined
  if (workspace) {
    void capturePane(activeTab(workspace).active)
  }
}

export const capturePane = async (paneId: string): Promise<void> => {
  const pane = paneOf(paneId)
  if (!pane) {
    return
  }
  try {
    if (isBrowserPane(pane)) {
      const shot = await requestBrowser<BrowserCapture>({ type: 'browser.screenshot', pane: paneId, viewport: pane.viewport ?? BrowserViewport.Desktop, fullPage: false })
      useCaptureStore.getState().open({ paneId, source: `la page ${shot.url}`, image: PNG_PREFIX + shot.png, width: shot.width, height: shot.height })
    } else {
      const cropped = await cropToElement(await takeWindow(), document.querySelector(`[data-pane-id="${paneId}"]`), 'Pane introuvable à l’écran : affichez-le avant de le capturer.')
      useCaptureStore.getState().open({ paneId, source: `le terminal ${folderName(pane.path) || pane.path}`, ...cropped })
    }
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}

const compose = async (draft: CaptureDraft, shapes: CaptureShape[]): Promise<HTMLCanvasElement> => {
  const image = await loadImage(draft.image)
  const canvas = document.createElement('canvas')
  canvas.width = draft.width
  canvas.height = draft.height
  const context = canvas.getContext('2d')
  if (context) {
    context.drawImage(image, 0, 0, draft.width, draft.height)
    drawShapes(context, shapes, draft.width)
  }
  return canvas
}

export const copyCapture = async (draft: CaptureDraft, shapes: CaptureShape[]): Promise<void> => {
  const canvas = await compose(draft, shapes)
  const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/png'))
  try {
    if (!blob) {
      throw new Error('empty')
    }
    await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })])
    useHostStore.getState().setStatus('Capture copiée.')
  } catch {
    useHostStore.getState().setStatus('Copie de l’image impossible.', StatusLevel.Error)
  }
}

export const sendCapture = async (draft: CaptureDraft, shapes: CaptureShape[]): Promise<boolean> => {
  try {
    const canvas = await compose(draft, shapes)
    const content = canvas.toDataURL('image/png').slice(PNG_PREFIX.length)
    const saved = await askCapture<{ path: string }>('capture.saved', (request) => bridge.send({ type: 'capture.save', request, content }))
    const markers = markersOf(shapes).length
    keepCaptureWithTask(draft.paneId, saved.path, draft.source)
    sendExtractToClaudeFrom(draft.paneId, {
      kind: PieceKind.Capture,
      label: markers === 0 ? 'Capture' : `Capture · ${markers === 1 ? '1 repère' : `${markers} repères`}`,
      heading: `Capture annotée de ${draft.source} : ${saved.path} (image PNG ; lis-la pour voir les repères)`,
      body: notesOf(shapes).join('\n'),
    })
    return true
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
    return false
  }
}
