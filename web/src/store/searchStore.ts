import { create } from 'zustand'
import type { SearchFile, SearchQuery } from '../bridge/searchMessages'

export interface SearchResult {
  root: string
  files: SearchFile[]
  total: number
  truncated: boolean
}

interface SearchState extends SearchQuery {
  request: number | null
  running: boolean
  result: SearchResult | null
  error: string | null
  collapsed: Record<string, boolean>
  setQuery: (patch: Partial<SearchQuery>) => void
  start: (request: number) => void
  receive: (request: number, result: SearchResult) => void
  fail: (request: number, error: string) => void
  clear: () => void
  toggleFile: (relative: string) => void
}

export const useSearchStore = create<SearchState>()((set, get) => ({
  pattern: '',
  matchCase: false,
  wholeWord: false,
  regex: false,
  allWorktrees: false,
  request: null,
  running: false,
  result: null,
  error: null,
  collapsed: {},
  setQuery: (patch) => set(patch),
  start: (request) => set({ request, running: true, error: null }),
  receive: (request, result) => {
    if (get().request === request) {
      set({ running: false, result, error: null, collapsed: {} })
    }
  },
  fail: (request, error) => {
    if (get().request === request) {
      set({ running: false, result: null, error })
    }
  },
  clear: () => set({ request: null, running: false, result: null, error: null }),
  toggleFile: (relative) => set((state) => ({ collapsed: { ...state.collapsed, [relative]: !state.collapsed[relative] } })),
}))
