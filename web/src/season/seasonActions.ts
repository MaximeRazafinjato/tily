import type { AdventDoorResult, EventCosmetic, SeasonState, SleighPass } from '../bridge/seasonMessages'
import { bridge } from '../bridge/bridge'
import type { CosmeticSlot } from '../companions/cosmetics/cosmeticCatalog'
import { useHostStore } from '../store/hostStore'
import { useSeasonStore } from '../store/seasonStore'

export const receiveSeason = (season: SeasonState): void => useSeasonStore.getState().setSeason(season)

export const eventCosmeticLocked = (slot: CosmeticSlot, id: string): boolean =>
  useSeasonStore.getState().season?.cosmetics.find((cosmetic) => cosmetic.slot === slot && cosmetic.id === id)?.locked ?? false

export const openAdventDoor = (day: number): void => bridge.send({ type: 'season.openDoor', day })

export const openSleighGift = (pass: string, x: number, y: number): void => {
  useSeasonStore.getState().setOpening({ pass, x, y })
  bridge.send({ type: 'season.giftOpened', pass })
}

export const giftOpeningDone = (): void => useSeasonStore.getState().setOpening(null)

export const greetSleigh = (): void => bridge.send({ type: 'season.sleighClicked' })

export const summonSleigh = (): void => bridge.send({ type: 'season.adminSleigh' })

export const resetSeason = (): void => bridge.send({ type: 'season.adminReset' })

export const toggleCalendar = (): void => {
  const { calendarOpen, setCalendarOpen, season } = useSeasonStore.getState()
  setCalendarOpen(!calendarOpen && Boolean(season?.active))
}

export const closeCalendar = (): void => useSeasonStore.getState().setCalendarOpen(false)

const WRAPPED_KEY = 'tily-wrapped-shown'

export const wrappedAvailable = (season: SeasonState): boolean => season.active && (season.today.slice(5) >= '12-25' || season.today.slice(5, 7) === '01')

export const openWrapped = (): void => useSeasonStore.getState().setWrappedOpen(true)

export const closeWrapped = (): void => useSeasonStore.getState().setWrappedOpen(false)

export const openWrappedOnce = (season: SeasonState): void => {
  if (!wrappedAvailable(season)) {
    return
  }
  try {
    if (localStorage.getItem(WRAPPED_KEY) === String(season.event.year)) {
      return
    }
    localStorage.setItem(WRAPPED_KEY, String(season.event.year))
  } catch {
    return
  }
  openWrapped()
}

export const receiveDoorOpened = (door: AdventDoorResult): void => {
  const { setLastDoor, setSleigh } = useSeasonStore.getState()
  setLastDoor(door)
  if (!door.alreadyOpened) {
    useHostStore.getState().setStatus(`🎄 Case ${door.day} : « ${door.cosmetic.name} » rejoint la garde-robe (Événements)`)
  }
  if (door.sleigh) {
    setSleigh(door.sleigh)
  }
}

export const receiveSleigh = (pass: SleighPass): void => useSeasonStore.getState().setSleigh(pass)

export const sleighPassed = (pass: SleighPass): void => {
  const { setSleigh, setGift } = useSeasonStore.getState()
  setSleigh(null)
  if (pass.gift) {
    setGift(pass)
  }
}

export const receiveGift = (cosmetic: EventCosmetic): void => {
  const { setGift, setRevealed } = useSeasonStore.getState()
  setGift(null)
  setRevealed(cosmetic)
  useHostStore.getState().setStatus(`🎁 Cadeau du Père Noël : « ${cosmetic.name} » rejoint la garde-robe (Événements)`)
}

export const doorOpenedToday = (season: SeasonState): boolean => season.advent.openableUntil === 0 || season.advent.opened.some((door) => door.day === season.advent.openableUntil)
