import { bridge } from '../bridge/bridge'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import type { ReviewStatus } from '../bridge/reviewMessages'

const REPLY_TIMEOUT_MS = 30_000

export const loadReviewStatus = (path: string): Promise<ReviewStatus> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas lu l’état de la revue à temps.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type !== 'review.status' && type !== 'review.failed') {
        return
      }
      clearTimeout(timer)
      stop()
      if (type === 'review.failed') {
        reject(new Error((message as { message: string }).message))
      } else {
        resolve((message as { status: ReviewStatus }).status)
      }
    })
    bridge.send({ type: 'review.status', request, path })
  })
