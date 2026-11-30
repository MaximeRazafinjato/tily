import type { Achievement } from '../bridge/achievementMessages'
import { CosmeticTier } from '../companions/cosmetics/cosmeticCatalog'

export enum AchievementStatus {
  All = 'all',
  InProgress = 'inProgress',
  Unlocked = 'unlocked',
}

export interface TierGroup {
  tier: CosmeticTier
  achievements: Achievement[]
  unlocked: number
  total: number
}

export const TIERS = Object.values(CosmeticTier)

export const isUnlocked = (achievement: Achievement): boolean => achievement.unlockedAt !== undefined

const matchesStatus = (achievement: Achievement, status: AchievementStatus): boolean =>
  status === AchievementStatus.All || (status === AchievementStatus.Unlocked) === isUnlocked(achievement)

export const countByStatus = (achievements: Achievement[], status: AchievementStatus): number => achievements.filter((achievement) => matchesStatus(achievement, status)).length

const closestFirst = (first: Achievement, second: Achievement): number => {
  if (isUnlocked(first) !== isUnlocked(second)) {
    return isUnlocked(first) ? 1 : -1
  }
  if (isUnlocked(first)) {
    return (second.unlockedAt ?? '').localeCompare(first.unlockedAt ?? '')
  }
  return second.progress / second.goal - first.progress / first.goal
}

export const tierGroupsOf = (achievements: Achievement[], status: AchievementStatus, tier: CosmeticTier | null): TierGroup[] =>
  TIERS.filter((candidate) => tier === null || candidate === tier)
    .map((candidate) => {
      const ofTier = achievements.filter((achievement) => achievement.tier === candidate)
      return {
        tier: candidate,
        achievements: ofTier.filter((achievement) => matchesStatus(achievement, status)).sort(closestFirst),
        unlocked: ofTier.filter(isUnlocked).length,
        total: ofTier.length,
      }
    })
    .filter((group) => group.achievements.length > 0)
