import { create } from 'zustand'
import { askForge } from '../bridge/askForge'
import { bridge } from '../bridge/bridge'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { ReviewVerdict, type ReviewPublication } from '../bridge/reviewMessages'
import { useHostStore } from '../store/hostStore'
import { useReviewStore } from '../store/reviewStore'

const REPLY_TIMEOUT_MS = 30_000

const VERDICT_DONE: Record<ReviewVerdict, string> = {
  [ReviewVerdict.Comment]: 'commentée',
  [ReviewVerdict.RequestChanges]: 'modifications demandées',
  [ReviewVerdict.Approve]: 'approuvée',
}

interface PublishState {
  open: boolean
  verdict: ReviewVerdict
  body: string
  busy: boolean
  error: string | null
  set: (patch: Partial<Omit<PublishState, 'set'>>) => void
}

const initial = { open: false, verdict: ReviewVerdict.Comment, body: '', busy: false, error: null }

export const usePublishStore = create<PublishState>()((set) => ({
  ...initial,
  set: (patch) => set(patch),
}))

export const openReviewPublish = (): void => usePublishStore.getState().set({ open: true, error: null })

export const closeReviewPublish = (): void => usePublishStore.getState().set({ ...initial })

export const changeReviewPublish = (patch: { verdict?: ReviewVerdict; body?: string }): void => usePublishStore.getState().set({ ...patch, error: null })

const readPublication = (path: string): Promise<ReviewPublication> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas préparé la revue à temps.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type !== 'review.publication' && type !== 'review.failed') {
        return
      }
      clearTimeout(timer)
      stop()
      if (type === 'review.failed') {
        reject(new Error((message as { message: string }).message))
      } else {
        resolve((message as { publication: ReviewPublication }).publication)
      }
    })
    bridge.send({ type: 'review.publication', request, path })
  })

const doneMessage = (reference: string, verdict: ReviewVerdict, count: number): string =>
  `Revue publiée sur ${reference} : ${VERDICT_DONE[verdict]}${count > 0 ? `, ${count} remarque${count > 1 ? 's' : ''}` : ''}.`

export const publishReview = async (): Promise<void> => {
  const { summary, mergeRequest, request } = useReviewStore.getState()
  const { verdict, body, busy, set } = usePublishStore.getState()
  if (!summary || !mergeRequest || busy) {
    return
  }
  set({ busy: true, error: null })
  try {
    const publication = await readPublication(summary.root)
    await askForge('forge.reviewPublished', (forgeRequest) =>
      bridge.send({
        type: 'forge.publishReview',
        request: forgeRequest,
        path: summary.root,
        number: mergeRequest.number,
        forgeReview: { verdict, body, base: publication.base, head: publication.head, comments: publication.comments },
      }),
    )
    if (publication.ids.length > 0) {
      bridge.send({ type: 'review.sent', request, path: summary.root, ids: publication.ids, reference: publication.head })
    }
    closeReviewPublish()
    useHostStore.getState().setStatus(doneMessage(mergeRequest.reference, verdict, publication.comments.length))
  } catch (failure) {
    set({ busy: false, error: (failure as Error).message })
  }
}
