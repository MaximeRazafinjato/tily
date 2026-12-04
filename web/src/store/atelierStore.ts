import { create } from 'zustand'
import { recurrenceDraftOf, type RecurrenceDraft } from '../model/missions'
import { MissionAutonomy, MissionKind } from '../model/session'

export interface MissionDraft {
  title: string
  objective: string
  kind: MissionKind
  autonomy: MissionAutonomy
  trustRoot: boolean
  skipBypassPrompt: boolean
  recurrence: RecurrenceDraft
}

export interface AtelierRoot {
  path: string
  trusted: boolean
}

interface AtelierState {
  screenOpen: boolean
  missionId: string | null
  returnWorkspace: string | null
  draft: MissionDraft | null
  root: AtelierRoot | null
  error: string | null
  starting: boolean
  openScreen: (returnWorkspace: string | null) => void
  closeScreen: () => void
  selectMission: (missionId: string | null) => void
  openDraft: () => void
  changeDraft: (patch: Partial<MissionDraft>) => void
  closeDraft: () => void
  setError: (error: string | null) => void
  setStarting: (starting: boolean) => void
  setRoot: (root: AtelierRoot | null) => void
}

export const EMPTY_MISSION: MissionDraft = { title: '', objective: '', kind: MissionKind.Research, autonomy: MissionAutonomy.All, trustRoot: true, skipBypassPrompt: false, recurrence: recurrenceDraftOf(undefined) }

export const useAtelierStore = create<AtelierState>()((set) => ({
  screenOpen: false,
  missionId: null,
  returnWorkspace: null,
  draft: null,
  root: null,
  error: null,
  starting: false,
  openScreen: (returnWorkspace) => set({ screenOpen: true, returnWorkspace }),
  closeScreen: () => set({ screenOpen: false }),
  selectMission: (missionId) => set({ missionId }),
  openDraft: () => set({ draft: { ...EMPTY_MISSION }, error: null, starting: false }),
  changeDraft: (patch) => set((state) => (state.draft ? { draft: { ...state.draft, ...patch } } : state)),
  closeDraft: () => set({ draft: null, error: null, starting: false }),
  setError: (error) => set({ error, starting: false }),
  setStarting: (starting) => set({ starting }),
  setRoot: (root) => set({ root }),
}))

export const newMissionOpen = (): boolean => useAtelierStore.getState().draft !== null
