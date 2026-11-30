import type { SeasonState } from '../bridge/seasonMessages'
import { bridge } from '../bridge/bridge'
import type { CosmeticSlot } from '../companions/cosmetics/cosmeticCatalog'
import { useSeasonStore } from '../store/seasonStore'

export const receiveSeason = (season: SeasonState): void => useSeasonStore.getState().setSeason(season)

export const eventCosmeticLocked = (slot: CosmeticSlot, id: string): boolean =>
  useSeasonStore.getState().season?.cosmetics.find((cosmetic) => cosmetic.slot === slot && cosmetic.id === id)?.locked ?? false

export const openAdventDoor = (day: number): void => bridge.send({ type: 'season.openDoor', day })

export const openSleighGift = (pass: string): void => bridge.send({ type: 'season.giftOpened', pass })

export const greetSleigh = (): void => bridge.send({ type: 'season.sleighClicked' })
