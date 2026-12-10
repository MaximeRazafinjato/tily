import { bridge } from '../bridge/bridge'
import { useSyncStore } from '../store/syncStore'
import { useUiStore } from '../store/uiStore'
import { dismissSyncAlert } from '../sync/syncActions'
import { formatSyncDate, SYNC_ALERT_TEXTS } from '../sync/syncLabels'
import { Icon } from './Icon'
import { IconName } from './iconName'
import type { SettingsSection } from './settingsSections'
import { SYNC_DANGER } from './syncDialogStyles'

const SYNC_SETTINGS_SECTION = 'sync' as SettingsSection
const TOAST_POSITION = 'pointer-events-none absolute top-11 left-1/2 z-20 w-[420px] -translate-x-1/2 max-w-[calc(100vw-24px)]'

interface SyncAlertBannerProps {
  toast?: boolean
  onShowDevices?: () => void
}

const openSyncSettings = (): void => {
  bridge.send({ type: 'settings.get' })
  useUiStore.getState().openSettings(SYNC_SETTINGS_SECTION)
}

export function SyncAlertBanner({ toast = false, onShowDevices = openSyncSettings }: SyncAlertBannerProps) {
  const alerts = useSyncStore((store) => store.alerts)
  if (alerts.length === 0) {
    return null
  }

  return (
    <div role="region" aria-live="polite" aria-label="Alertes de synchronisation" className={`flex flex-col gap-2 ${toast ? TOAST_POSITION : ''}`}>
      {alerts.map(({ kind, at }) => {
        const handleDismiss = () => dismissSyncAlert(kind)
        return (
          <div key={kind} role="alert" data-floating-toast={toast || undefined} className="pointer-events-auto flex items-start gap-2 rounded-lg border border-tily-error bg-tily-panel px-3 py-2 text-[12px] shadow-xl">
            <span className="flex min-w-0 flex-1 flex-col gap-1">
              <span className="break-words text-tily-error">{SYNC_ALERT_TEXTS[kind]}</span>
              <span className="text-[11px] text-tily-muted">{`Détectée le ${formatSyncDate(at)}`}</span>
              <span>
                <button type="button" className={SYNC_DANGER} onClick={onShowDevices}>
                  Voir les PC
                </button>
              </span>
            </span>
            <button type="button" className="flex size-[18px] shrink-0 cursor-pointer items-center justify-center rounded text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink" aria-label="Ignorer cette alerte" data-tip="Ignorer l’alerte" onClick={handleDismiss}>
              <Icon name={IconName.Close} size={10} />
            </button>
          </div>
        )
      })}
    </div>
  )
}
