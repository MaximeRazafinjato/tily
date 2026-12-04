import { create } from 'zustand'
import { MissionAutonomy } from '../model/session'
import type { TeamConfigRead } from '../task/teamConfig'

export enum TaskSource {
  Text = 'text',
  Issue = 'issue',
  Template = 'template',
}

export interface TaskDraft {
  title: string
  brief: string
  branch: string
  branchEdited: boolean
  repository: string
  project: string
  base: string
  planFirst: boolean
  autonomy: MissionAutonomy
  skipBypassPrompt?: boolean
  install: boolean
  database: boolean
  source: TaskSource
  issue: number | null
  template: string | null
  group?: string
  team?: TeamConfigRead | null
  teamDeclined?: boolean
}

interface TaskState {
  draft: TaskDraft | null
  error: string | null
  starting: boolean
  atelierOpen: boolean
  cursor: number
  openDraft: (draft: TaskDraft) => void
  changeDraft: (patch: Partial<TaskDraft>) => void
  closeDraft: () => void
  setError: (error: string | null) => void
  setStarting: (starting: boolean) => void
  setAtelierOpen: (open: boolean) => void
  setCursor: (cursor: number) => void
}

export const useTaskStore = create<TaskState>()((set) => ({
  draft: null,
  error: null,
  starting: false,
  atelierOpen: false,
  cursor: 0,
  openDraft: (draft) => set({ draft, error: null, starting: false }),
  changeDraft: (patch) => set((state) => (state.draft ? { draft: { ...state.draft, ...patch } } : state)),
  closeDraft: () => set({ draft: null, error: null, starting: false }),
  setError: (error) => set({ error, starting: false }),
  setStarting: (starting) => set({ starting }),
  setAtelierOpen: (atelierOpen) => set({ atelierOpen, cursor: 0 }),
  setCursor: (cursor) => set({ cursor }),
}))

export const newTaskOpen = (): boolean => useTaskStore.getState().draft !== null
