import type { CosmeticSlot, CosmeticTier } from '../companions/cosmetics/cosmeticCatalog'

export const NOEL_EVENT = 'noel'

export enum SeasonMode {
  Auto = 'auto',
  Always = 'always',
  Never = 'never',
}

export enum SnowIntensity {
  Off = 'off',
  VeryLight = 'very-light',
  Flakes = 'flakes',
  Normal = 'normal',
}

export interface AmbianceSeason {
  mode: SeasonMode
  snow: SnowIntensity
  jingleSound: boolean
}

export interface SeasonEvent {
  id: string
  year: number
  name: string
}

export interface AdventDoor {
  day: number
  openedAt: string
}

export interface AdventState {
  year: number
  opened: AdventDoor[]
  openableUntil: number
}

export interface EventCosmetic {
  slot: CosmeticSlot
  id: string
  name: string
  description: string
  tier: CosmeticTier
  event: string
  day?: number
  exclusive: boolean
  obtainedAt?: string
  eventYear?: number
  locked: boolean
}

export interface SleighPass {
  id: string
  gift?: EventCosmetic
  christmasEve: boolean
}

export interface SeasonState {
  mode: SeasonMode
  active: boolean
  today: string
  event: SeasonEvent
  daysUntilChristmas?: number
  advent: AdventState
  cosmetics: EventCosmetic[]
  sleighGiftsLeft: number
  pendingGift?: SleighPass
}

export interface AdventDoorResult {
  day: number
  cosmetic: EventCosmetic
  alreadyOpened: boolean
  sleigh?: SleighPass
}

export type SeasonHostMessage =
  | { type: 'season.state'; season: SeasonState }
  | { type: 'season.doorOpened'; door: AdventDoorResult }
  | { type: 'season.sleigh'; pass: SleighPass }
  | { type: 'season.giftReceived'; pass: string; cosmetic: EventCosmetic }

export type SeasonWebMessage = { type: 'season.openDoor'; day: number } | { type: 'season.giftOpened'; pass: string } | { type: 'season.sleighClicked' } | { type: 'season.adminSleigh' } | { type: 'season.adminReset' }
