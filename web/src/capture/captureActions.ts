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

const cropWindow = async (png: string, paneId: string): Promise<{ image: string; width: number; height: number }> => {
  const element = document.querySelector(`[data-pane-id="${paneId}"]`)
  const bounds = element?.getBoundingClientRect()
  if (!bounds) {
    throw new Error('Pane introuvable à l’écran : affichez-le avant de le capturer.')
  }
  const whole = await loadImage(PNG_PREFIX + png)
  const scale = whole.naturalWidth / window.innerWidth
  const width = Math.round(bounds.width * scale)
  const height = Math.round(bounds.height * scale)
  const canvas = document.createElement('canvas')
  canvas.width = width
  canvas.height = height
  canvas.getContext('2d')?.drawImage(whole, Math.round(bounds.left * scale), Math.round(bounds.top * scale), width, height, 0, 0, width, height)
  return { image: canvas.toDataURL('image/png'), width, height }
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
      const taken = await askCapture<{ png: string }>('capture.taken', (request) => bridge.send({ type: 'capture.window', request }))
      const cropped = await cropWindow(taken.png, paneId)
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
