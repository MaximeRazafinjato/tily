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
}

export enum StatGroup {
  Agents = 'agents',
  Companions = 'companions',
  Usage = 'usage',
  Git = 'git',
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

export interface AchievementsSnapshot {
  enabled: boolean
  stats: StatValue[]
  achievements: Achievement[]
}

export type AchievementHostMessage = { type: 'achievements.state'; achievements: AchievementsSnapshot } | { type: 'achievements.unlocked'; achievements: UnlockedAchievement[] }

export type AchievementWebMessage =
  | { type: 'stats.add'; stat: StatKind }
  | { type: 'achievements.seen'; achievement: string }
  | { type: 'achievements.unlockAll' }
  | { type: 'achievements.reset' }
