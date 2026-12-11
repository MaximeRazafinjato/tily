import { useState, type ChangeEvent, type KeyboardEvent } from 'react'
import { joinSyncByPassphrase, setSyncPassphrase } from '../sync/syncActions'
import { SettingsField } from './SettingsField'
import { SETTINGS_HINT, SETTINGS_INPUT, SETTINGS_LABEL } from './settingsStyles'
import { SYNC_ACTIONS, SYNC_WARNING } from './syncSettingsStyles'
import { SYNC_PRIMARY, SYNC_SECONDARY } from './syncDialogStyles'

interface SyncPassphraseFieldsProps {
  joining: boolean
  busy: boolean
  defined?: boolean
  suggested?: boolean
}

const PASSPHRASE_ID = 'sync-passphrase'
const CONFIRMATION_ID = 'sync-passphrase-confirmation'
const JOIN_TIP = 'La phrase secrète définie depuis un PC déjà synchronisé.'
const SET_TIP =
  'Secours facultatif quand aucun PC appairé n’est disponible. Au moins 6 mots de 3 lettres ou plus, dont 5 différents, et 24 caractères ; ni le nom du PC ni votre courriel. La définir ou la changer crée une nouvelle clé de chiffrement. Quiconque la devine peut lire votre configuration sans laisser de trace.'
const SUGGESTED = 'Le retrait d’un PC a invalidé la phrase secrète : définissez-en une nouvelle, différente de l’ancienne.'
const MISMATCH = 'Les deux saisies diffèrent.'

const submitOnEnter = (submit: () => void) => (event: KeyboardEvent<HTMLInputElement>) => {
  if (event.key === 'Enter') {
    event.preventDefault()
    submit()
  }
}

export function SyncPassphraseFields({ joining, busy, defined = false, suggested = false }: SyncPassphraseFieldsProps) {
  const [editing, setEditing] = useState(false)
  const [passphrase, setPassphrase] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const mismatch = !joining && confirmation.length > 0 && confirmation !== passphrase
  const ready = !busy && passphrase.length > 0 && (joining || confirmation === passphrase)
  const handlePassphraseChange = (event: ChangeEvent<HTMLInputElement>) => setPassphrase(event.target.value)
  const handleConfirmationChange = (event: ChangeEvent<HTMLInputElement>) => setConfirmation(event.target.value)
  const reset = () => {
    setPassphrase('')
    setConfirmation('')
  }
  const handleSubmit = () => {
    if (!ready) {
      return
    }
    if (joining) {
      joinSyncByPassphrase(passphrase)
    } else {
      setSyncPassphrase(passphrase)
      setEditing(false)
    }
    reset()
  }
  const handleEdit = () => setEditing(true)
  const handleCancel = () => {
    reset()
    setEditing(false)
  }
  const handleKeyDown = submitOnEnter(handleSubmit)
  const passphraseInput = (
    <input id={PASSPHRASE_ID} type="password" className={SETTINGS_INPUT} value={passphrase} autoComplete="off" spellCheck={false} data-sync-field="" onChange={handlePassphraseChange} onKeyDown={handleKeyDown} />
  )

  if (joining) {
    return (
      <SettingsField label="Phrase secrète" htmlFor={PASSPHRASE_ID} tip={JOIN_TIP}>
        <span className="flex gap-1">
          {passphraseInput}
          <button type="button" className={`${SYNC_PRIMARY} shrink-0`} aria-disabled={!ready} data-tip="Entrée" onClick={handleSubmit}>
            Rejoindre
          </button>
        </span>
      </SettingsField>
    )
  }

  return (
    <SettingsField label="Phrase secrète" htmlFor={editing ? PASSPHRASE_ID : undefined} tip={SET_TIP}>
      {suggested && <span className={SYNC_WARNING}>{SUGGESTED}</span>}
      {editing ? (
        <>
          {passphraseInput}
          <label htmlFor={CONFIRMATION_ID} className={SETTINGS_HINT}>
            Confirmation
          </label>
          <input id={CONFIRMATION_ID} type="password" className={SETTINGS_INPUT} value={confirmation} autoComplete="off" spellCheck={false} data-sync-field="" onChange={handleConfirmationChange} onKeyDown={handleKeyDown} />
          {mismatch && <span className={SYNC_WARNING}>{MISMATCH}</span>}
          <span className={SYNC_ACTIONS}>
            <button type="button" className={SYNC_PRIMARY} aria-disabled={!ready} data-tip="Entrée" onClick={handleSubmit}>
              Enregistrer la phrase
            </button>
            <button type="button" className={SYNC_SECONDARY} onClick={handleCancel}>
              Annuler
            </button>
          </span>
        </>
      ) : (
        <span className="flex items-center gap-3">
          <span className={`${SETTINGS_LABEL} min-w-0 flex-1`}>{defined ? 'Définie' : 'Non définie'}</span>
          <button type="button" className={SYNC_SECONDARY} aria-disabled={busy} onClick={busy ? undefined : handleEdit}>
            {defined ? 'Changer' : 'Définir'}
          </button>
        </span>
      )}
    </SettingsField>
  )
}
