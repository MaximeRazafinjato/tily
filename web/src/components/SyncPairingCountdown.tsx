import { formatSyncCountdown, syncSecondsLeft } from '../sync/syncSettingsText'
import { SETTINGS_HINT } from './settingsStyles'
import { SYNC_WARNING } from './syncSettingsStyles'
import { useClock } from './useClock'

interface SyncPairingCountdownProps {
  expiresAt?: string
}

const CLOCK_MS = 1000

export function SyncPairingCountdown({ expiresAt }: SyncPairingCountdownProps) {
  const now = useClock(true, CLOCK_MS)
  const secondsLeft = syncSecondsLeft(expiresAt, now)

  return <span className={secondsLeft > 0 ? SETTINGS_HINT : SYNC_WARNING}>{secondsLeft > 0 ? `Expire dans ${formatSyncCountdown(secondsLeft)}` : 'Code expiré'}</span>
}
