import { useState, type ChangeEvent, type KeyboardEvent } from 'react'
import { joinSyncByCode } from '../sync/syncActions'
import { SettingsField } from './SettingsField'
import { SETTINGS_PRIMARY } from './settingsStyles'
import { SYNC_CODE_INPUT } from './syncSettingsStyles'

interface SyncPairingFieldProps {
  busy: boolean
}

const CODE_ID = 'sync-pairing-code'
const CODE_MAX_LENGTH = 32
const TIP = 'Sur un PC déjà synchronisé : Paramètres > Synchronisation > Ajouter un PC. Le code est valable 10 minutes et ne passe jamais par Google.'

export function SyncPairingField({ busy }: SyncPairingFieldProps) {
  const [code, setCode] = useState('')
  const ready = !busy && code.trim().length > 0
  const handleChange = (event: ChangeEvent<HTMLInputElement>) => setCode(event.target.value)
  const handleJoin = () => {
    if (!ready) {
      return
    }
    joinSyncByCode(code.trim())
    setCode('')
  }
  const handleKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'Enter') {
      event.preventDefault()
      handleJoin()
    }
  }

  return (
    <SettingsField label="Code d’un PC appairé" htmlFor={CODE_ID} tip={TIP}>
      <span className="flex gap-1">
        <input
          id={CODE_ID}
          type="text"
          className={`${SYNC_CODE_INPUT} uppercase`}
          value={code}
          placeholder="XXXX-XXXX-XXXX-XXXX"
          maxLength={CODE_MAX_LENGTH}
          autoComplete="off"
          spellCheck={false}
          data-sync-field=""
          onChange={handleChange}
          onKeyDown={handleKeyDown}
        />
        <button type="button" className={`${SETTINGS_PRIMARY} shrink-0`} aria-disabled={!ready} data-tip="Entrée" onClick={handleJoin}>
          Rejoindre
        </button>
      </span>
    </SettingsField>
  )
}
