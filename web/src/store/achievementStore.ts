import { create } from 'zustand'
import type { AchievementsSnapshot } from '../bridge/achievementMessages'
import type { CosmeticTier } from '../companions/cosmetics/cosmeticCatalog'

export interface AchievementToast {
  key: number
  name: string
  tier: CosmeticTier
  detail: string
}

interface AchievementState {
  snapshot: AchievementsSnapshot | null
  toasts: AchievementToast[]
  setSnapshot: (snapshot: AchievementsSnapshot) => void
  addToast: (toast: AchievementToast) => void
  dismissToast: (key: number) => void
}

export const useAchievementStore = create<AchievementState>((set) => ({
  snapshot: null,
  toasts: [],
  setSnapshot: (snapshot) => set({ snapshot }),
  addToast: (toast) => set((state) => ({ toasts: [...state.toasts, toast] })),
  dismissToast: (key) => set((state) => ({ toasts: state.toasts.filter((toast) => toast.key !== key) })),
}))
