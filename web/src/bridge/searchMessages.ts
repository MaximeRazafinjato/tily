export interface SearchMatch {
  line: number
  column: number
  text: string
}

export interface SearchFile {
  path: string
  relative: string
  matches: SearchMatch[]
  worktree?: string | null
}

export interface SearchQuery {
  pattern: string
  matchCase: boolean
  wholeWord: boolean
  regex: boolean
  allWorktrees: boolean
}

export type SearchHostMessage =
  | { type: 'search.results'; request: number; root: string; files: SearchFile[]; total: number; truncated: boolean }
  | { type: 'search.failed'; request: number; message: string }

export type SearchWebMessage = { type: 'search.run'; request: number; path: string } & SearchQuery
