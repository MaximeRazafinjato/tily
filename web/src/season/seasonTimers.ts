import { recordStat } from '../achievements/achievementActions'
import { playFireworks } from '../ambiance/alerts/canvasAlerts'
import { AmbianceGradientType, AmbianceSource } from '../bridge/appearanceMessages'
import { StatKind } from '../bridge/achievementMessages'
import { AgentState } from '../bridge/messages'
import { useAgentStore } from '../store/agentStore'
import { useAppearanceStore } from '../store/appearanceStore'

const MINUTE_MS = 60_000
const CHECK_MS = 10_000
const FIREWORKS_SHOWS = 6
const FIREWORKS_GAP_MS = 2200
const NEW_YEAR_COLORS = ['#ffd84a', '#ff5a8a', '#5ab4ff', '#5ad87a', '#c77dff', '#ff8a3a']

const firesideActive = (): boolean => {
  const ambiance = useAppearanceStore.getState().ambiance
  return Boolean(ambiance?.enabled && ambiance.background.enabled && ambiance.background.source === AmbianceSource.Gradient && ambiance.gradient.type === AmbianceGradientType.Cheminee)
}

const agentWorking = (): boolean => Object.values(useAgentStore.getState().agents).some((agent) => agent.state === AgentState.Working)

const newYearKey = (now: Date): string => `tily-new-year-${now.getFullYear()}`

export const playNewYearFireworks = (): void => {
  for (let show = 0; show < FIREWORKS_SHOWS; show++) {
    setTimeout(() => playFireworks(NEW_YEAR_COLORS[show % NEW_YEAR_COLORS.length]), show * FIREWORKS_GAP_MS)
  }
}

const celebrateNewYear = (now: Date): void => {
  if (now.getMonth() !== 0 || now.getDate() !== 1 || now.getHours() !== 0 || now.getMinutes() > 4) {
    return
  }
  try {
    if (sessionStorage.getItem(newYearKey(now))) {
      return
    }
    sessionStorage.setItem(newYearKey(now), '1')
  } catch {
    return
  }
  playNewYearFireworks()
}

export const startSeasonTimers = (): (() => void) => {
  const fireside = setInterval(() => {
    if (firesideActive() && agentWorking()) {
      recordStat(StatKind.FiresideMinutes)
    }
  }, MINUTE_MS)
  const newYear = setInterval(() => celebrateNewYear(new Date()), CHECK_MS)
  return () => {
    clearInterval(fireside)
    clearInterval(newYear)
  }
}
