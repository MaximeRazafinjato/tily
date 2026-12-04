import type { ReviewPublicationComment, ReviewVerdict } from './reviewMessages'

export enum ForgeKind {
  GitHub = 'github',
  GitLab = 'gitlab',
}

export enum MergeRequestState {
  Open = 'open',
  Merged = 'merged',
  Closed = 'closed',
}

export enum MergeRequestReview {
  None = 'none',
  Approved = 'approved',
  ChangesRequested = 'changesRequested',
  ReviewRequired = 'reviewRequired',
}

export interface ForgeRemote {
  kind: ForgeKind
  host: string
  project: string
  webUrl: string
}

export enum ForgeCheckState {
  Pending = 'pending',
  Success = 'success',
  Failure = 'failure',
  Skipped = 'skipped',
}

export interface ForgeCheck {
  name: string
  state: ForgeCheckState
  url: string
  job?: string | null
}

export interface ForgeChecks {
  overall?: ForgeCheckState | null
  checks: ForgeCheck[]
}

export interface ForgeCheckLog {
  name: string
  url: string
  log: string
}

export interface ForgeNote {
  author: string
  body: string
}

export interface ForgeDiscussion {
  id: string
  path?: string | null
  line?: number | null
  resolved: boolean
  url: string
  notes: ForgeNote[]
}

export interface ForgeAutoMerge {
  allowed: boolean
  enabled: boolean
  reason?: string | null
}

export interface ForgeIssue {
  number: number
  title: string
  body: string
  url: string
  labels: string[]
}

export interface ForgeIssueList {
  forge: ForgeRemote
  mine: boolean
  issues: ForgeIssue[]
}

export interface ForgeUser {
  login: string
  name: string
}

export interface MergeRequest {
  number: number
  reference: string
  title: string
  state: MergeRequestState
  draft: boolean
  review: MergeRequestReview
  author: ForgeUser
  assignees: ForgeUser[]
  reviewers: ForgeUser[]
  labels: string[]
  sourceBranch: string
  targetBranch: string
  url: string
  createdAt: string
  updatedAt: string
}

export interface MergeRequestList {
  forge: ForgeRemote
  items: MergeRequest[]
  truncated: boolean
  currentUser?: string
}

export interface BranchMergeRequests {
  forge?: ForgeRemote
  items: MergeRequest[]
  error?: string
  creatable?: boolean
}

export interface ForgeLabel {
  name: string
  color: string
  description: string
}

export interface MergeRequestInput {
  sourceBranch: string
  targetBranch: string
  title: string
  description: string
  reviewers: string[]
  assignee: string | null
  labels: string[]
  draft: boolean
}

export interface MergeRequestCreated {
  number: number
  reference: string
  url: string
  warnings: string[]
}

export interface BranchPublication {
  local: boolean
  published: boolean
  ahead: number
  needsPush: boolean
}

export interface MergeRequestBranchInfo {
  source: string
  target: string
  publication: BranchPublication
  commits: number
  title: string
  description: string
  existing: MergeRequest[]
  error?: string
}

export interface MergeRequestEdit {
  number: number
  reference: string
  url: string
  input: MergeRequestInput
  assignees: ForgeUser[]
}

export interface MergeRequestUpdated {
  number: number
  reference: string
  closed: boolean
  warnings: string[]
}

export interface MergeRequestFormData {
  forge: ForgeRemote
  root: string
  currentUser?: string
  members: ForgeUser[]
  labels: ForgeLabel[]
  sourceBranches: string[]
  targetBranches: string[]
  defaultTarget: string
  branch: MergeRequestBranchInfo
  warnings: string[]
  edit?: MergeRequestEdit | null
}

export type ForgeHostMessage =
  | { type: 'forge.listed'; request: number; path: string; list?: MergeRequestList; error?: string }
  | { type: 'forge.issues'; request: number; list?: ForgeIssueList; error?: string }
  | { type: 'forge.checks'; request: number; checks?: ForgeChecks; error?: string }
  | { type: 'forge.discussions'; request: number; discussions?: ForgeDiscussion[]; error?: string }
  | { type: 'forge.replied'; request: number; done?: boolean; error?: string }
  | { type: 'forge.resolved'; request: number; done?: boolean; error?: string }
  | { type: 'forge.checkLog'; request: number; log?: ForgeCheckLog; error?: string }
  | { type: 'forge.autoMerge'; request: number; autoMerge?: ForgeAutoMerge; error?: string }
  | { type: 'forge.issueClosed'; request: number; done?: boolean; error?: string }
  | { type: 'forge.reviewPublished'; request: number; done?: boolean; error?: string }
  | { type: 'forge.autoMergeSet'; request: number; autoMerge?: ForgeAutoMerge; error?: string }
  | { type: 'forge.branchListed'; path: string; branch: string; merged?: boolean; result: BranchMergeRequests }
  | { type: 'forge.formLoaded'; request: number; path: string; form?: MergeRequestFormData; error?: string }
  | { type: 'forge.compared'; request: number; path: string; branch?: MergeRequestBranchInfo; error?: string }
  | { type: 'forge.created'; request: number; path: string; source?: string; created?: MergeRequestCreated; error?: string }
  | { type: 'forge.updated'; request: number; path: string; source?: string; updated?: MergeRequestUpdated; error?: string }

export type ForgeWebMessage =
  | { type: 'forge.issues'; request: number; path: string; enabled: boolean; body?: string }
  | { type: 'forge.checks'; request: number; path: string; number: number }
  | { type: 'forge.discussions'; request: number; path: string; number: number }
  | { type: 'forge.reply'; request: number; path: string; number: number; id: string; body: string }
  | { type: 'forge.resolve'; request: number; path: string; number: number; id: string }
  | { type: 'forge.checkLog'; request: number; path: string; id?: string; name: string; url: string }
  | { type: 'forge.autoMerge'; request: number; path: string; number: number }
  | { type: 'forge.closeIssue'; request: number; path: string; number: number }
  | { type: 'forge.publishReview'; request: number; path: string; number: number; forgeReview: { verdict: ReviewVerdict; body: string; base: string; head: string; comments: ReviewPublicationComment[] } }
  | { type: 'forge.setAutoMerge'; request: number; path: string; number: number; enabled: boolean }
  | { type: 'forge.list'; request: number; path: string }
  | { type: 'forge.branch'; path: string; branch: string; force: boolean; merged?: boolean }
  | { type: 'forge.form'; request: number; path: string; branch?: string; target?: string; number?: number }
  | { type: 'forge.compare'; request: number; path: string; branch: string; target: string; number?: number }
  | { type: 'forge.create'; request: number; path: string; push: boolean; mergeRequest: MergeRequestInput }
  | { type: 'forge.update'; request: number; path: string; number: number; push: boolean; close: boolean; original: MergeRequestInput; mergeRequest: MergeRequestInput }
