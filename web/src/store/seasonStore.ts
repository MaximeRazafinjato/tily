import { create } from 'zustand'
import type { AdventDoorResult, SeasonState, SleighPass } from '../bridge/seasonMessages'

interface SeasonStoreState {
  season: SeasonState | null
  calendarOpen: boolean
  openingDay: number | null
  lastDoor: AdventDoorResult | null
  sleigh: SleighPass | null
  gift: SleighPass | null
  setSeason: (season: SeasonState) => void
  setCalendarOpen: (open: boolean) => void
  setOpeningDay: (day: number | null) => void
  setLastDoor: (door: AdventDoorResult | null) => void
  setSleigh: (pass: SleighPass | null) => void
  setGift: (pass: SleighPass | null) => void
}

export const useSeasonStore = create<SeasonStoreState>((set) => ({
  season: null,
  calendarOpen: false,
  openingDay: null,
  lastDoor: null,
  sleigh: null,
  gift: null,
  setSeason: (season) => set((state) => ({ season, gift: state.gift ?? season.pendingGift ?? null, calendarOpen: state.calendarOpen && season.active })),
  setCalendarOpen: (calendarOpen) => set({ calendarOpen, openingDay: null }),
  setOpeningDay: (openingDay) => set({ openingDay }),
  setLastDoor: (lastDoor) => set({ lastDoor }),
  setSleigh: (sleigh) => set({ sleigh }),
  setGift: (gift) => set({ gift }),
}))
