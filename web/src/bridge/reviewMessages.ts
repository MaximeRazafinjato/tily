import type { GitDiff } from './gitMessages'

export enum ReviewScope {
  Branch = 'branch',
  SinceReview = 'sinceReview',
  Uncommitted = 'uncommitted',
}

export interface ReviewFile {
  path: string
  oldPath?: string
  status: string
  added: number
  removed: number
  binary: boolean
  blob: string
  seen: boolean
}

export interface ReviewSummary {
  root: string
  branch?: string
  baseLabel: string
  scope: ReviewScope
  from: string
  to: string
  files: ReviewFile[]
  lastSentAtUtc?: string
  seenCount: number
  remainingLines: number
}

export type ReviewHostMessage =
  | { type: 'review.summary'; request: number; summary?: ReviewSummary }
  | { type: 'review.diffLoaded'; request: number; diff: GitDiff }
  | { type: 'review.failed'; request: number; message: string; output?: string }

export type ReviewWebMessage =
  | { type: 'review.open'; request: number; path: string; scope: ReviewScope }
  | { type: 'review.diff'; request: number; path: string; commit: string; reference: string; file: string; oldFile?: string }
  | { type: 'review.seen'; request: number; path: string; file: string; enabled: boolean }
