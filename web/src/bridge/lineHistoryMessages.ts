export interface LineCommit {
  sha: string
  short: string
  author: string
  email: string
  date: string
  subject: string
  reference: string | null
  branches: string[]
}

export interface LineHistory {
  root: string
  relative: string
  line: number
  text: string
  uncommitted: boolean
  commits: LineCommit[]
  truncated: boolean
}

export type LineHistoryHostMessage = { type: 'lines.read'; request: number; history: LineHistory } | { type: 'lines.failed'; request: number; message: string }

export type LineHistoryWebMessage = { type: 'lines.history'; request: number; path: string; line: number; commit?: string }
