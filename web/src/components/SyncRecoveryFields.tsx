import { useState, type ChangeEvent, type KeyboardEvent } from 'react'
import { askSyncConfirmation, joinSyncByRecoveryKey } from '../sync/syncActions'
import { SyncConfirmationKind } from '../sync/syncConfirmations'
import { SettingsField } from './SettingsField'
import { SETTINGS_LABEL } from './settingsStyles'
import { SYNC_CODE_INPUT } from './syncSettingsStyles'
import { SYNC_PRIMARY, SYNC_SECONDARY } from './syncDialogStyles'

interface SyncRecoveryFieldsProps {
  joining: boolean
  busy: boolean
}

const RECOVERY_ID = 'sync-recovery-key'
const JOIN_TIP = 'La clé de 56 caractères affichée une seule fois à l’activation, ou à son dernier renouvellement.'
const RENEW_TIP = 'Affichée une seule fois, à conserver hors de Tily : elle permet de rejoindre la synchronisation si aucun PC appairé n’est disponible. Tily ne la garde nulle part.'

const renewRecoveryKey = (): void => askSyncConfirmation({ kind: SyncConfirmationKind.RenewRecoveryKey })

export function SyncRecoveryFields({ joining, busy }: SyncRecoveryFieldsProps) {
  const [recoveryKey, setRecoveryKey] = useState('')
  const ready = !busy && recoveryKey.trim().length > 0
  const handleChange = (event: ChangeEvent<HTMLInputElement>) => setRecoveryKey(event.target.value)
  const handleJoin = () => {
    if (!ready) {
      return
    }
    joinSyncByRecoveryKey(recoveryKey.trim())
    setRecoveryKey('')
  }
  const handleKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'Enter') {
      event.preventDefault()
      handleJoin()
    }
  }

  if (!joining) {
    return (
      <SettingsField label="Clé de secours" tip={RENEW_TIP}>
        <span className="flex items-center gap-3">
          <span className={`${SETTINGS_LABEL} min-w-0 flex-1`}>Conservée hors de Tily</span>
          <button type="button" className={SYNC_SECONDARY} aria-disabled={busy} onClick={busy ? undefined : renewRecoveryKey}>
            Renouveler
          </button>
        </span>
      </SettingsField>
    )
  }

  return (
    <SettingsField label="Clé de secours" htmlFor={RECOVERY_ID} tip={JOIN_TIP}>
      <span className="flex gap-1">
        <input id={RECOVERY_ID} type="password" className={SYNC_CODE_INPUT} value={recoveryKey} autoComplete="off" spellCheck={false} data-sync-field="" onChange={handleChange} onKeyDown={handleKeyDown} />
        <button type="button" className={`${SYNC_PRIMARY} shrink-0`} aria-disabled={!ready} data-tip="Entrée" onClick={handleJoin}>
          Rejoindre
        </button>
      </span>
    </SettingsField>
  )
}
