import { create } from 'zustand'
import type { SeasonState } from '../bridge/seasonMessages'

interface SeasonStoreState {
  season: SeasonState | null
  setSeason: (season: SeasonState) => void
}

export const useSeasonStore = create<SeasonStoreState>((set) => ({
  season: null,
  setSeason: (season) => set({ season }),
}))
