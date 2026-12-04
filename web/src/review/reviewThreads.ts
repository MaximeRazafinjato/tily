import { useEffect } from 'react'
import type { ForgeDiscussion } from '../bridge/forgeMessages'
import type { ReviewMergeRequest } from '../bridge/reviewMessages'
import { useReviewStore } from '../store/reviewStore'
import { discussionsKey, loadTaskDiscussions, useDiscussionsStore } from '../task/taskDiscussions'
import { selectReviewFile } from './reviewActions'

const REFRESH_MS = 60_000
const NO_THREADS: ForgeDiscussion[] = []

export const useMergeRequestThreads = (root: string | undefined, mergeRequest: ReviewMergeRequest | null): ForgeDiscussion[] => {
  const number = mergeRequest?.number
  const threads = useDiscussionsStore((state) => (root && number ? state.byKey[discussionsKey(root, number)] : undefined))

  useEffect(() => {
    if (!root || !number) {
      return
    }
    const refresh = () => void loadTaskDiscussions(root, number).catch(() => undefined)
    refresh()
    const timer = window.setInterval(refresh, REFRESH_MS)
    return () => window.clearInterval(timer)
  }, [root, number])

  return threads ?? NO_THREADS
}

export const showReviewThread = (discussion: ForgeDiscussion): void => {
  const { selected, selectLines, summary } = useReviewStore.getState()
  if (!discussion.path || !summary?.files.some((file) => file.path === discussion.path)) {
    return
  }
  if (discussion.path !== selected) {
    selectReviewFile(discussion.path)
  }
  if (discussion.line) {
    selectLines({ anchor: discussion.line, cursor: discussion.line })
  }
}
