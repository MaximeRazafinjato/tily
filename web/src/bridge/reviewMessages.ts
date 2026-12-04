import type { GitDiff } from './gitMessages'

export enum ReviewScope {
  Branch = 'branch',
  SinceReview = 'sinceReview',
  Uncommitted = 'uncommitted',
  Turn = 'turn',
  MergeRequest = 'mergeRequest',
}

export interface ReviewStatus {
  files: number
  seen: number
  drafts: number
  sent: number
  suggestions: number
}

export interface ReviewTurn {
  from: string
  to: string
  label: string
}

export interface ReviewMergeRequest {
  number: number
  reference: string
  title: string
  author: string
  source: string
  target: string
  url: string
  kind: string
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

export enum ReviewCommentStatus {
  Draft = 'draft',
  Sent = 'sent',
  Resolved = 'resolved',
  Suggested = 'suggested',
}

export enum ReviewCommentFate {
  None = 'none',
  Answered = 'answered',
  Untouched = 'untouched',
  Changed = 'changed',
}

export interface ReviewComment {
  id: string
  path: string
  line: number
  endLine: number
  text: string
  status: ReviewCommentStatus
  createdAtUtc: string
  anchor: string[]
  sentAtUtc?: string
  reply?: string
  repliedAtUtc?: string
  fate: ReviewCommentFate
}

export interface ReviewSummary {
  root: string
  branch?: string
  baseLabel: string
  scope: ReviewScope
  from: string
  to: string
  files: ReviewFile[]
  comments: ReviewComment[]
  lastSentAtUtc?: string
  seenCount: number
  remainingLines: number
  draftCount: number
  mergeRequest?: ReviewMergeRequest | null
}

export interface ReviewMessage {
  text: string
  ids: string[]
  tree: string
}

export enum ReviewVerdict {
  Comment = 'comment',
  RequestChanges = 'requestChanges',
  Approve = 'approve',
}

export interface ReviewPublicationComment {
  path: string
  oldPath?: string | null
  line: number
  endLine: number
  oldLine?: number | null
  text: string
}

export interface ReviewPublication {
  base: string
  head: string
  ids: string[]
  comments: ReviewPublicationComment[]
}

export type ReviewHostMessage =
  | { type: 'review.summary'; request: number; summary?: ReviewSummary }
  | { type: 'review.diffLoaded'; request: number; diff: GitDiff }
  | { type: 'review.composed'; request: number; message: ReviewMessage }
  | { type: 'review.changed'; root: string }
  | { type: 'review.reviewer'; request: number; command: string; prompt: string; label: string }
  | { type: 'review.status'; request: number; status: ReviewStatus }
  | { type: 'review.failed'; request: number; message: string; output?: string }
  | { type: 'review.publication'; request: number; publication: ReviewPublication }

export type ReviewWebMessage =
  | { type: 'review.open'; request: number; path: string; scope: ReviewScope; commit?: string; reference?: string; title?: string; reviewTarget?: ReviewMergeRequest }
  | { type: 'review.diff'; request: number; path: string; commit: string; reference: string; file: string; oldFile?: string }
  | { type: 'review.seen'; request: number; path: string; file: string; enabled: boolean }
  | { type: 'review.comment'; request: number; path: string; file: string; line: number; endLine: number; body: string; id?: string }
  | { type: 'review.uncomment'; request: number; path: string; id: string }
  | { type: 'review.resolve'; request: number; path: string; id: string; enabled: boolean }
  | { type: 'review.resend'; request: number; path: string; id: string }
  | { type: 'review.compose'; request: number; path: string }
  | { type: 'review.reviewer'; request: number; path: string }
  | { type: 'review.status'; request: number; path: string }
  | { type: 'review.sent'; request: number; path: string; ids: string[]; reference: string }
  | { type: 'review.publication'; request: number; path: string }
