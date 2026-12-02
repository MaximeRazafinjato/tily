import { bridge } from '../bridge/bridge'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { panesOf, type TaskCapture } from '../model/session'
import { CAPTURE_SOURCE_MAX, clampText } from '../model/tasks'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { useCaptureStore } from './captureActions'

const REPLY_TIMEOUT_MS = 15_000
const MAX_CAPTURES = 20
const PNG_PREFIX = 'data:image/png;base64,'

const images = new Map<string, Promise<string>>()

const readCapture = (name: string): Promise<string> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas relu la capture à temps.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type !== 'capture.read' && type !== 'capture.failed') {
        return
      }
      clearTimeout(timer)
      stop()
      if (type === 'capture.failed') {
        reject(new Error((message as { message: string }).message))
      } else {
        resolve(PNG_PREFIX + (message as { png: string }).png)
      }
    })
    bridge.send({ type: 'capture.read', request, name })
  })

export const captureImage = (name: string): Promise<string> => {
  const known = images.get(name)
  if (known) {
    return known
  }
  const loading = readCapture(name)
  images.set(name, loading)
  loading.catch(() => images.delete(name))
  return loading
}

const fileName = (path: string): string => path.slice(Math.max(path.lastIndexOf('\\'), path.lastIndexOf('/')) + 1)

export const keepCaptureWithTask = (paneId: string, path: string, source: string): void =>
  useSessionStore.getState().change((draft) => {
    const workspace = draft.workspaces.find((candidate) => candidate.task && candidate.tabs.some((tab) => panesOf(tab.tree).some((pane) => pane.id === paneId)))
    if (workspace?.task) {
      const capture: TaskCapture = { file: fileName(path), source: clampText(source, CAPTURE_SOURCE_MAX), atUtc: new Date().toISOString() }
      workspace.task.captures = [...(workspace.task.captures ?? []), capture].slice(-MAX_CAPTURES)
    }
  })

export const forgetTaskCapture = (workspaceId: string, file: string): void =>
  useSessionStore.getState().change((draft) => {
    const task = draft.workspaces.find((workspace) => workspace.id === workspaceId)?.task
    if (task) {
      task.captures = (task.captures ?? []).filter((capture) => capture.file !== file)
    }
  })

const sizeOf = (image: string): Promise<{ width: number; height: number }> =>
  new Promise((resolve, reject) => {
    const element = new Image()
    element.onload = () => resolve({ width: element.naturalWidth, height: element.naturalHeight })
    element.onerror = () => reject(new Error('Image de la capture illisible.'))
    element.src = image
  })

export const reopenTaskCapture = async (paneId: string, capture: TaskCapture): Promise<void> => {
  try {
    const image = await captureImage(capture.file)
    useCaptureStore.getState().open({ paneId, source: capture.source, image, ...(await sizeOf(image)) })
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}
