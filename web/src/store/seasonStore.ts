import { create } from 'zustand'
import type { AdventDoorResult, EventCosmetic, SeasonState, SleighPass } from '../bridge/seasonMessages'

export interface GiftOpening {
  pass: string
  x: number
  y: number
}

interface SeasonStoreState {
  season: SeasonState | null
  calendarOpen: boolean
  wrappedOpen: boolean
  openingDay: number | null
  lastDoor: AdventDoorResult | null
  sleigh: SleighPass | null
  gift: SleighPass | null
  opening: GiftOpening | null
  revealed: EventCosmetic | null
  setSeason: (season: SeasonState) => void
  setCalendarOpen: (open: boolean) => void
  setWrappedOpen: (open: boolean) => void
  setOpeningDay: (day: number | null) => void
  setLastDoor: (door: AdventDoorResult | null) => void
  setSleigh: (pass: SleighPass | null) => void
  setGift: (pass: SleighPass | null) => void
  setOpening: (opening: GiftOpening | null) => void
  setRevealed: (cosmetic: EventCosmetic | null) => void
}

export const useSeasonStore = create<SeasonStoreState>((set) => ({
  season: null,
  calendarOpen: false,
  wrappedOpen: false,
  openingDay: null,
  lastDoor: null,
  sleigh: null,
  gift: null,
  opening: null,
  revealed: null,
  setSeason: (season) => set((state) => ({ season, gift: state.gift ?? season.pendingGift ?? null, calendarOpen: state.calendarOpen && season.active })),
  setCalendarOpen: (calendarOpen) => set({ calendarOpen, openingDay: null }),
  setWrappedOpen: (wrappedOpen) => set({ wrappedOpen, calendarOpen: false }),
  setOpeningDay: (openingDay) => set({ openingDay }),
  setLastDoor: (lastDoor) => set({ lastDoor }),
  setSleigh: (sleigh) => set({ sleigh }),
  setGift: (gift) => set({ gift }),
  setOpening: (opening) => set({ opening, revealed: null }),
  setRevealed: (revealed) => set({ revealed }),
}))
