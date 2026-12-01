import type { Achievement, AchievementsSnapshot, CosmeticRef, StatKind, UnlockedAchievement, UnlockedEventAchievement } from '../bridge/achievementMessages'
import type { CompanionOutfit } from '../bridge/appearanceMessages'
import { bridge } from '../bridge/bridge'
import { requestCelebration } from '../companions/achievementCelebration'
import { WARDROBE, type CosmeticSlot } from '../companions/cosmetics/cosmeticCatalog'
import { SettingsSection } from '../components/settingsSections'
import { eventCosmeticLocked } from '../season/seasonActions'
import { useAchievementStore } from '../store/achievementStore'
import { useHostStore } from '../store/hostStore'
import { useUiStore } from '../store/uiStore'

const TOAST_DURATION_MS = 3000

let toastKey = 0

export const receiveAchievements = (snapshot: AchievementsSnapshot): void => useAchievementStore.getState().setSnapshot(snapshot)

export const cosmeticNameOf = ({ slot, id }: CosmeticRef): string => WARDROBE.find((category) => category.slot === slot)?.items.find((item) => item.id === id)?.name ?? id

export const achievementRewarding = (slot: CosmeticSlot, id: string): Achievement | undefined =>
  useAchievementStore.getState().snapshot?.achievements.find((achievement) => achievement.reward.slot === slot && achievement.reward.id === id)

export const cosmeticLocked = (slot: CosmeticSlot, id: string): boolean => achievementRewarding(slot, id)?.locked ?? eventCosmeticLocked(slot, id)

export const wearableOutfit = (outfit: CompanionOutfit): CompanionOutfit =>
  Object.fromEntries(WARDROBE.flatMap(({ slot }) => (outfit[slot] && !cosmeticLocked(slot, outfit[slot]) ? [[slot, outfit[slot]]] : [])))

export const announceAchievements = (unlocked: UnlockedAchievement[]): void => {
  const { addToast, dismissToast } = useAchievementStore.getState()
  unlocked.forEach((achievement) => {
    const key = ++toastKey
    addToast({ key, name: achievement.name, tier: achievement.tier, detail: `${cosmeticNameOf(achievement.reward)} rejoint la garde-robe` })
    setTimeout(() => dismissToast(key), TOAST_DURATION_MS)
  })
  const [first] = unlocked
  useHostStore.getState().setStatus(unlocked.length === 1 ? `🏆 Succès débloqué : « ${first.name} », ${cosmeticNameOf(first.reward)} rejoint la garde-robe` : `🏆 ${unlocked.length} succès débloqués, de nouveaux cosmétiques rejoignent la garde-robe`)
  requestCelebration()
}

export const announceEventAchievements = (unlocked: UnlockedEventAchievement[]): void => {
  const { addToast, dismissToast } = useAchievementStore.getState()
  unlocked.forEach((achievement) => {
    const key = ++toastKey
    addToast({ key, name: achievement.name, tier: achievement.tier, detail: `${eventNameOf(achievement.event, achievement.eventYear)}${achievement.secret ? ' · secret' : ''}` })
    setTimeout(() => dismissToast(key), TOAST_DURATION_MS)
  })
  const [first] = unlocked
  useHostStore.getState().setStatus(unlocked.length === 1 ? `🎄 Succès d’hiver débloqué : « ${first.name} »` : `🎄 ${unlocked.length} succès d’hiver débloqués`)
  requestCelebration()
}

export const eventNameOf = (event: string, year: number | undefined): string => `${event === 'noel' ? 'Noël' : event}${year ? ` ${year}` : ''}`

export const openAchievements = (toastKeyToDismiss: number): void => {
  useAchievementStore.getState().dismissToast(toastKeyToDismiss)
  bridge.send({ type: 'settings.get' })
  useUiStore.getState().openSettings(SettingsSection.Achievements)
}

export const recordStat = (stat: StatKind): void => bridge.send({ type: 'stats.add', stat })

export const markAchievementSeen = (achievement: Achievement | undefined): void => {
  if (achievement?.unseen) {
    bridge.send({ type: 'achievements.seen', achievement: achievement.id })
  }
}

export const unlockAllAchievements = (): void => bridge.send({ type: 'achievements.unlockAll' })

export const resetAchievements = (): void => bridge.send({ type: 'achievements.reset' })
