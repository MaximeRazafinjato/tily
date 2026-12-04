import { create } from 'zustand'
import { bridge } from '../bridge/bridge'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'

const REPLY_TIMEOUT_MS = 15_000

interface BypassPromptState {
  skipped: boolean | null
}

export const useBypassPromptStore = create<BypassPromptState>()(() => ({ skipped: null }))

const ask = (send: (request: number) => void, expected: string): Promise<boolean> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas répondu à temps sur le réglage de Claude Code.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type !== expected && type !== 'atelier.failed') {
        return
      }
      clearTimeout(timer)
      stop()
      if (type === 'atelier.failed') {
        reject(new Error((message as { message: string }).message))
      } else {
        resolve((message as { skipped: boolean }).skipped)
      }
    })
    send(request)
  })

export const loadBypassPrompt = (): void => {
  void ask((request) => bridge.send({ type: 'atelier.bypassPrompt', request }), 'atelier.bypassPrompt').then(
    (skipped) => useBypassPromptStore.setState({ skipped }),
    () => useBypassPromptStore.setState({ skipped: null }),
  )
}

export const skipBypassPromptIfAsked = async (asked: boolean, fullAutonomy: boolean): Promise<void> => {
  if (!asked || !fullAutonomy || useBypassPromptStore.getState().skipped !== false) {
    return
  }
  const skipped = await ask((request) => bridge.send({ type: 'atelier.skipBypassPrompt', request }), 'atelier.bypassPromptSkipped')
  useBypassPromptStore.setState({ skipped })
}
