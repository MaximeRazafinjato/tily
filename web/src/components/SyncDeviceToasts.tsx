import type { SyncDevice } from '../bridge/syncMessages'
import { useSyncStore } from '../store/syncStore'
import { acknowledgeSyncDevice, askSyncConfirmation } from '../sync/syncActions'
import { SyncConfirmationKind } from '../sync/syncConfirmations'
import { formatSyncDate, SYNC_JOIN_METHOD_LABELS } from '../sync/syncLabels'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_DANGER, SYNC_SECONDARY } from './syncDialogStyles'

const UNKNOWN_METHOD = 'une méthode inconnue'

const noticeText = ({ name, method, addedAt, fingerprint }: SyncDevice): string =>
  `Nouveau PC « ${syncVisibleText(name)} » ajouté par ${method ? SYNC_JOIN_METHOD_LABELS[method] : UNKNOWN_METHOD} le ${formatSyncDate(addedAt)}. Empreinte ${syncVisibleText(fingerprint)}, à comparer avec celle affichée sur ce PC (Paramètres > Synchronisation).`

export function SyncDeviceToasts() {
  const notices = useSyncStore((store) => store.deviceNotices)
  if (notices.length === 0) {
    return null
  }

  return (
    <div role="region" aria-live="polite" aria-label="PC ajoutés à la synchronisation" className="pointer-events-none absolute bottom-8 left-3 z-20 flex w-[400px] max-w-[calc(100vw-24px)] flex-col gap-2">
      {notices.map((device) => {
        const handleRemove = () => askSyncConfirmation({ kind: SyncConfirmationKind.RemoveDevice, id: device.id, name: syncVisibleText(device.name) })
        const handleAcknowledge = () => acknowledgeSyncDevice(device.id)
        return (
          <div key={device.id} role="status" data-floating-toast className="pointer-events-auto flex flex-col gap-2 rounded-lg border border-tily-warning/60 bg-tily-panel px-3 py-2 text-[12px] shadow-xl">
            <p className="break-words text-tily-ink">{noticeText(device)}</p>
            <div className="flex items-center justify-end gap-2">
              <button type="button" className={SYNC_DANGER} onClick={handleRemove}>
                Retirer
              </button>
              <button type="button" className={SYNC_SECONDARY} onClick={handleAcknowledge}>
                Je reconnais ce PC
              </button>
            </div>
          </div>
        )
      })}
    </div>
  )
}
