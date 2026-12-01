import { listenReplies, newAgentRequest } from './requestListeners'

const REPLY_TIMEOUT_MS = 30_000

export const askForge = <T>(type: string, send: (request: number) => void): Promise<T> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('La forge n’a pas répondu à temps.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (replyType, message) => {
      if (replyType !== type) {
        return
      }
      clearTimeout(timer)
      stop()
      const error = (message as { error?: string }).error
      if (error) {
        reject(new Error(error))
      } else {
        resolve(message as T)
      }
    })
    send(request)
  })
