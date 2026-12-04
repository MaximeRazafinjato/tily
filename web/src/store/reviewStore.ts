import { markOnboarding, OnboardingStep } from '../onboarding/onboardingActions'
import { create } from 'zustand'
import type { GitDiff } from '../bridge/gitMessages'
import { ReviewScope, type ReviewMergeRequest, type ReviewSummary, type ReviewTurn } from '../bridge/reviewMessages'

export interface ReviewLines {
  anchor: number
  cursor: number
}

export interface ReviewComposer {
  id: string | null
  path: string
  line: number
  endLine: number
  text: string
}

export const linesRange = (lines: ReviewLines): { line: number; endLine: number } => ({ line: Math.min(lines.anchor, lines.cursor), endLine: Math.max(lines.anchor, lines.cursor) })

interface ReviewState {
  open: boolean
  originPaneId: string | null
  folder: string | null
  scope: ReviewScope
  turn: ReviewTurn | null
  setTurn: (turn: ReviewTurn | null) => void
  mergeRequest: ReviewMergeRequest | null
  setMergeRequest: (mergeRequest: ReviewMergeRequest | null) => void
  request: number
  loading: boolean
  summary: ReviewSummary | null
  error: string | null
  selected: string | null
  diffRequest: number
  diff: GitDiff | null
  diffError: string | null
  lines: ReviewLines | null
  composer: ReviewComposer | null
  selectLines: (lines: ReviewLines | null) => void
  openComposer: (composer: ReviewComposer) => void
  setComposerText: (text: string) => void
  closeComposer: () => void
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
  turn: null,
  mergeRequest: null,
  loading: false,
  summary: null,
  error: null,
  selected: null,
  diff: null,
  diffError: null,
  lines: null,
  composer: null,
}

export const useReviewStore = create<ReviewState>()((set, get) => ({
  ...closed,
  request: 0,
  diffRequest: FIRST_DIFF_REQUEST,
  start: (folder, originPaneId) => {
    markOnboarding(OnboardingStep.Review)
    set({ ...closed, open: true, folder, originPaneId })
  },
  setTurn: (turn) => set({ turn }),
  setMergeRequest: (mergeRequest) => set({ mergeRequest }),
  requestSummary: (scope) => {
    const request = get().request + 1
    set({ request, scope, loading: true, error: null })
    return request
  },
  receiveSummary: (summary) => set({ summary, scope: summary.scope, loading: false, error: null }),
  fail: (message) => set({ loading: false, error: message }),
  select: (path) => {
    const diffRequest = get().diffRequest + 1
    set((state) => ({ selected: path, diffRequest, diff: null, diffError: null, lines: null, composer: state.composer?.path === path ? state.composer : null }))
    return diffRequest
  },
  selectLines: (lines) => set({ lines }),
  openComposer: (composer) => set({ composer }),
  setComposerText: (text) => set((state) => (state.composer ? { composer: { ...state.composer, text } } : state)),
  closeComposer: () => set({ composer: null }),
  receiveDiff: (diff) => set({ diff, diffError: null }),
  failDiff: (message) => set({ diffError: message }),
  close: () => set({ ...closed }),
}))

export const reviewOpen = (): boolean => useReviewStore.getState().open
