import type { SyncDevice, SyncPairingState } from '../bridge/syncMessages'
import { askSyncConfirmation, cancelSyncPairing, startSyncPairing } from '../sync/syncActions'
import { SyncConfirmationKind } from '../sync/syncConfirmations'
import { formatSyncDate } from '../sync/syncLabels'
import { SYNC_METHOD_LABELS } from '../sync/syncSettingsText'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SettingsField } from './SettingsField'
import { SETTINGS_HINT, SETTINGS_LABEL, SETTINGS_SECONDARY } from './settingsStyles'
import { SyncPairingCountdown } from './SyncPairingCountdown'
import { SYNC_DANGER } from './syncDialogStyles'
import { SYNC_FINGERPRINT } from './syncSettingsStyles'

interface SyncDeviceListProps {
  devices: SyncDevice[]
  pairing?: SyncPairingState
  busy: boolean
}

const NAME_MAX = 64
const DEVICES_TIP = 'Comparez l’empreinte de chaque PC avec celle affichée sur ce PC, dans Paramètres > Synchronisation. Retirer un PC change la clé de chiffrement : il ne peut plus rien lire de ce qui est envoyé ensuite.'
const PAIRING_TIP = 'Saisissez ce code sur le nouveau PC, dans Paramètres > Synchronisation. Il ne passe jamais par Google et ne sert qu’une fois.'

const addedText = ({ addedAt, method }: SyncDevice): string => {
  if (!addedAt && !method) {
    return ''
  }
  const when = addedAt ? ` le ${formatSyncDate(addedAt)}` : ''
  const how = method ? ` par ${SYNC_METHOD_LABELS[method]}` : ''
  return `Ajouté${when}${how}`
}

export function SyncDeviceList({ devices, pairing, busy }: SyncDeviceListProps) {
  const code = pairing?.code

  return (
    <>
      <SettingsField label="PC synchronisés" tip={DEVICES_TIP}>
        {devices.map((device) => {
          const name = syncVisibleText(device.name, NAME_MAX)
          const handleRemove = () => askSyncConfirmation({ kind: SyncConfirmationKind.RemoveDevice, id: device.id, name })
          return (
            <span key={device.id} className="flex items-center gap-2 rounded border border-tily-line px-2 py-1.5">
              <span className="flex min-w-0 flex-1 flex-col gap-0.5">
                <span className={`${SETTINGS_LABEL} truncate`}>{device.current ? `${name} (ce PC)` : name}</span>
                <span className={SYNC_FINGERPRINT}>{device.fingerprint}</span>
                <span className={SETTINGS_HINT}>{addedText(device)}</span>
              </span>
              {!device.current && (
                <button type="button" className={SYNC_DANGER} aria-disabled={busy} onClick={busy ? undefined : handleRemove}>
                  Retirer
                </button>
              )}
            </span>
          )
        })}
      </SettingsField>
      <SettingsField label="Ajouter un PC" tip={PAIRING_TIP}>
        {code ? (
          <span className="flex items-center gap-3">
            <span className="font-mono text-[15px] tracking-wider text-tily-ink select-all">{code}</span>
            <SyncPairingCountdown key={code} expiresAt={pairing?.expiresAt} />
            <button type="button" className={`${SETTINGS_SECONDARY} ml-auto`} onClick={cancelSyncPairing}>
              Annuler
            </button>
          </span>
        ) : (
          <span>
            <button type="button" className={SETTINGS_SECONDARY} aria-disabled={busy} onClick={busy ? undefined : startSyncPairing}>
              Ajouter un PC
            </button>
          </span>
        )}
      </SettingsField>
    </>
  )
}
