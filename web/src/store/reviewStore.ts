import { create } from 'zustand'
import type { GitDiff } from '../bridge/gitMessages'
import { ReviewScope, type ReviewSummary } from '../bridge/reviewMessages'

interface ReviewState {
  open: boolean
  originPaneId: string | null
  folder: string | null
  scope: ReviewScope
  request: number
  loading: boolean
  summary: ReviewSummary | null
  error: string | null
  selected: string | null
  diffRequest: number
  diff: GitDiff | null
  diffError: string | null
  start: (folder: string, originPaneId: string | null) => void
  requestSummary: (scope: ReviewScope) => number
  receiveSummary: (summary: ReviewSummary) => void
  fail: (message: string) => void
  select: (path: string | null) => number
  receiveDiff: (diff: GitDiff) => void
  failDiff: (message: string) => void
  close: () => void
}

const FIRST_DIFF_REQUEST = 500000

const closed = {
  open: false,
  originPaneId: null,
  folder: null,
  scope: ReviewScope.Branch,
  loading: false,
  summary: null,
  error: null,
  selected: null,
  diff: null,
  diffError: null,
}

export const useReviewStore = create<ReviewState>()((set, get) => ({
  ...closed,
  request: 0,
  diffRequest: FIRST_DIFF_REQUEST,
  start: (folder, originPaneId) => set({ ...closed, open: true, folder, originPaneId }),
  requestSummary: (scope) => {
    const request = get().request + 1
    set({ request, scope, loading: true, error: null })
    return request
  },
  receiveSummary: (summary) => set({ summary, scope: summary.scope, loading: false, error: null }),
  fail: (message) => set({ loading: false, error: message }),
  select: (path) => {
    const diffRequest = get().diffRequest + 1
    set({ selected: path, diffRequest, diff: null, diffError: null })
    return diffRequest
  },
  receiveDiff: (diff) => set({ diff, diffError: null }),
  failDiff: (message) => set({ diffError: message }),
  close: () => set({ ...closed }),
}))

export const reviewOpen = (): boolean => useReviewStore.getState().open
