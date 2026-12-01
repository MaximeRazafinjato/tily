import { playFireworks } from '../ambiance/alerts/canvasAlerts'
import { useSeasonStore } from '../store/seasonStore'

const CHECK_MS = 10_000
const FIREWORKS_SHOWS = 6
const FIREWORKS_GAP_MS = 2200
const NEW_YEAR_COLORS = ['#ffd84a', '#ff5a8a', '#5ab4ff', '#5ad87a', '#c77dff', '#ff8a3a']

const newYearKey = (now: Date): string => `tily-new-year-${now.getFullYear()}`

const playNewYearFireworks = (): void => {
  for (let show = 0; show < FIREWORKS_SHOWS; show++) {
    setTimeout(() => playFireworks(NEW_YEAR_COLORS[show % NEW_YEAR_COLORS.length]), show * FIREWORKS_GAP_MS)
  }
}

const celebrateNewYear = (now: Date): void => {
  if (!useSeasonStore.getState().season?.active || now.getMonth() !== 0 || now.getDate() !== 1 || now.getHours() !== 0 || now.getMinutes() > 4) {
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
  const newYear = setInterval(() => celebrateNewYear(new Date()), CHECK_MS)
  return () => {
    clearInterval(newYear)
  }
}
