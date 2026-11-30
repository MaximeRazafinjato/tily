import type { CosmeticSlot, CosmeticTier } from '../companions/cosmetics/cosmeticCatalog'

export enum StatKind {
  AgentTurns = 'agentTurns',
  AgentSessions = 'agentSessions',
  Subagents = 'subagents',
  ToolUses = 'toolUses',
  BashUses = 'bashUses',
  ReadUses = 'readUses',
  EditUses = 'editUses',
  SearchUses = 'searchUses',
  QuestionsAnswered = 'questionsAnswered',
  ContextPeak = 'contextPeak',
  ParallelAgents = 'parallelAgents',
  ShinyEncounters = 'shinyEncounters',
  Pets = 'pets',
  Throws = 'throws',
  Fetches = 'fetches',
  HighFives = 'highFives',
  Stored = 'stored',
  GoreExplosions = 'goreExplosions',
  MinutesOpen = 'minutesOpen',
  NightMinutes = 'nightMinutes',
  DaysUsed = 'daysUsed',
  BestStreak = 'bestStreak',
  WorkspacesCreated = 'workspacesCreated',
  TabsCreated = 'tabsCreated',
  PanesCreated = 'panesCreated',
  PaletteCommands = 'paletteCommands',
  WorktreesCreated = 'worktreesCreated',
  Commits = 'commits',
  Pushes = 'pushes',
  ConflictsResolved = 'conflictsResolved',
  MergeRequests = 'mergeRequests',
  AdventDoors = 'adventDoors',
  Snowballs = 'snowballs',
  ErrorFreeDays = 'errorFreeDays',
  SubagentsInADay = 'subagentsInADay',
  SeasonContextPeak = 'seasonContextPeak',
  ChristmasEveCommits = 'christmasEveCommits',
  Truces = 'truces',
  SleighGreetings = 'sleighGreetings',
  FiresideMinutes = 'firesideMinutes',
  HotChocolates = 'hotChocolates',
  SleighGifts = 'sleighGifts',
}

export enum StatGroup {
  Agents = 'agents',
  Companions = 'companions',
  Usage = 'usage',
  Git = 'git',
  Noel = 'noel',
}

export interface CosmeticRef {
  slot: CosmeticSlot
  id: string
}

export interface StatValue {
  stat: StatKind
  group: StatGroup
  label: string
  value: number
}

export interface Achievement {
  id: string
  name: string
  description: string
  tier: CosmeticTier
  stat: StatKind
  goal: number
  progress: number
  reward: CosmeticRef
  unlockedAt?: string
  locked: boolean
  unseen: boolean
}

export interface UnlockedAchievement {
  id: string
  name: string
  description: string
  tier: CosmeticTier
  reward: CosmeticRef
}

export interface EventAchievement {
  id: string
  name: string
  description: string
  tier: CosmeticTier
  stat: StatKind
  goal: number
  progress: number
  event: string
  secret: boolean
  eventYear?: number
  unlockedAt?: string
  unseen: boolean
}

export interface UnlockedEventAchievement {
  id: string
  name: string
  description: string
  tier: CosmeticTier
  event: string
  eventYear: number
  secret: boolean
}

export interface AchievementsSnapshot {
  enabled: boolean
  stats: StatValue[]
  achievements: Achievement[]
  eventAchievements: EventAchievement[]
}

export type AchievementHostMessage =
  | { type: 'achievements.state'; achievements: AchievementsSnapshot }
  | { type: 'achievements.unlocked'; achievements: UnlockedAchievement[] }
  | { type: 'events.unlocked'; achievements: UnlockedEventAchievement[] }

export type AchievementWebMessage =
  | { type: 'stats.add'; stat: StatKind }
  | { type: 'achievements.seen'; achievement: string }
  | { type: 'achievements.unlockAll' }
  | { type: 'achievements.reset' }
