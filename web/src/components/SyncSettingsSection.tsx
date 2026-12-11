import { useEffect, useState, type ChangeEvent, type KeyboardEvent, type ReactNode } from 'react'
import { SyncCategory, SyncDisconnectReason, SyncOperation, SyncPhase, type SyncState } from '../bridge/syncMessages'
import { useSyncStore } from '../store/syncStore'
import {
  askSyncConfirmation,
  cancelSyncConnect,
  cancelSyncPairing,
  connectSync,
  fetchSyncContent,
  openGooglePermissions,
  renameSyncDevice,
  republishSync,
  requestSyncActivation,
  requestSyncState,
  revokeSyncAccess,
  sendSyncContent,
  validateAllSyncContent,
} from '../sync/syncActions'
import { SyncConfirmationKind } from '../sync/syncConfirmations'
import { formatSyncDate } from '../sync/syncLabels'
import { SYNC_OPERATION_LABELS, SYNC_PHASE_MESSAGES, SYNC_REVOKED_MESSAGE } from '../sync/syncSettingsText'
import { SyncTransferAction, SyncTransferStatus, syncTransferPending, syncTransferResult, syncTransferRunning, type SyncTransfer } from '../sync/syncTransfer'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_CATEGORY_LABELS } from '../sync/syncWarnings'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { SettingsField } from './SettingsField'
import { SettingsGroupTitle } from './SettingsGroupTitle'
import { SettingsPanel } from './SettingsPanel'
import { SETTINGS_HINT, SETTINGS_INPUT, SETTINGS_LABEL } from './settingsStyles'
import { Spinner } from './Spinner'
import { SyncAlertBanner } from './SyncAlertBanner'
import { SyncApprovedFolders } from './SyncApprovedFolders'
import { SyncBackupList } from './SyncBackupList'
import { SyncCategoryFields } from './SyncCategoryFields'
import { SyncDeviceList } from './SyncDeviceList'
import { SyncPairingField } from './SyncPairingField'
import { SyncPassphraseFields } from './SyncPassphraseFields'
import { SyncRecoveryFields } from './SyncRecoveryFields'
import { SyncTransferButton } from './SyncTransferButton'
import { SYNC_DANGER, SYNC_PRIMARY, SYNC_SECONDARY } from './syncDialogStyles'
import { SYNC_ACTIONS, SYNC_FINGERPRINT, SYNC_WARNING } from './syncSettingsStyles'

interface SyncSettingsSectionProps {
  title: string
  unsaved: boolean
}

const NAME_ID = 'sync-device-name'
const NAME_MAX = 64
const ACCOUNT_MAX = 120
const PANEL_TIP =
  'Votre configuration est chiffrée et signée sur ce PC, puis rangée dans un dossier caché de votre Google Drive, réservé à Tily. Google voit le nombre de fichiers, leurs tailles arrondies, les dates d’envoi, le nombre de PC appairés et les dates des changements de leur liste, jamais leur contenu ni leurs noms.'
const INTRO = 'Retrouvez vos préférences, raccourcis et workspaces sur vos autres PC, par votre compte Google. Rien n’est envoyé tant que vous n’activez pas la synchronisation.'
const NAME_TIP = 'Affiché sur vos autres PC, avec l’empreinte de ce PC. 64 caractères au plus, unique parmi vos PC.'
const FINGERPRINT_TIP = 'Comparez-la avec celle affichée par l’autre PC avant d’accepter un appairage.'
const TRANSFER_TIP = 'Envoyer remplace sur le Drive les catégories cochées par la configuration enregistrée de ce PC. Récupérer affiche d’abord un aperçu de ce qui changerait ici.'
const UNSAVED_DRAFT = 'Modifications des Paramètres non enregistrées : l’envoi part des réglages enregistrés.'
const QUARANTINE_TIP = 'Les noms, notes et adresses reçus restent masqués pour Claude Code jusqu’à leur validation, ou jusqu’à ce que vous les modifiiez. Le texte des panes se valide pane par pane, depuis son bandeau.'
const REVOKE_TIP = 'Révoque le jeton Google de ce PC, qui devra se reconnecter. Pour couper l’accès d’un PC retiré, retirez aussi Tily des autorisations de votre compte Google, puis reconnectez vos autres PC.'
const JOIN_PHASES = [SyncPhase.NeedsPairing, SyncPhase.KeysLost, SyncPhase.Removed, SyncPhase.Diverged]
const TRANSFER_OPERATIONS = [SyncOperation.Sending, SyncOperation.Receiving]

const askReset = (): void => askSyncConfirmation({ kind: SyncConfirmationKind.Reset })
const askDisconnect = (): void => askSyncConfirmation({ kind: SyncConfirmationKind.Disconnect })
const forceSend = (): void => sendSyncContent(true)
const send = (): void => sendSyncContent()

const accountText = (state: SyncState): string => {
  if (state.fakeDrive) {
    return 'Drive local de test'
  }
  const shown = state.account?.email ?? state.account?.name
  return shown ? syncVisibleText(shown, ACCOUNT_MAX) : 'Compte Google connecté'
}

const transferText = (state: SyncState): string => {
  const { lastSent, lastReceived } = state
  return [lastSent ? `Dernier envoi le ${formatSyncDate(lastSent)}` : 'Aucun envoi', lastReceived ? `dernière réception le ${formatSyncDate(lastReceived)}` : 'aucune réception'].join(' · ')
}

const conflictText = (conflicts: SyncCategory[]): string =>
  `Conflit : ${conflicts.map((category) => SYNC_CATEGORY_LABELS[category]).join(', ')} ${conflicts.length > 1 ? 'ont été modifiées' : 'a été modifiée'} ici et sur un autre PC. Récupérez pour voir l’autre version, ou envoyez quand même pour la remplacer.`

const quarantineText = (count: number): string => (count > 1 ? `${count} noms, notes ou adresses reçus ne sont pas encore validés pour Claude Code.` : 'Un élément reçu (nom, note ou adresse) n’est pas encore validé pour Claude Code.')

const quarantinedTextText = (count: number): string =>
  `${count > 1 ? `${count} panes gardent` : 'Un pane garde'} un texte reçu masqué pour Claude Code : validez-le depuis le bandeau « Valider le texte » de ${count > 1 ? 'chaque' : 'ce'} pane.`

const accountField = (state: SyncState): ReactNode => (
  <SettingsField label="Compte">
    <span className={`flex items-center gap-2 ${SETTINGS_LABEL}`}>
      <Icon name={IconName.Cloud} className="shrink-0 text-tily-muted" />
      <span className="min-w-0 truncate">{accountText(state)}</span>
    </span>
  </SettingsField>
)

const phaseMessage = (phase: SyncPhase): ReactNode => {
  const message = SYNC_PHASE_MESSAGES[phase]
  return message && <p className={`col-span-2 ${phase === SyncPhase.Unavailable ? SETTINGS_HINT : SYNC_WARNING}`}>{message}</p>
}

const transferShown = (state: SyncState): boolean => state.phase === SyncPhase.Ready && state.busy !== undefined && TRANSFER_OPERATIONS.includes(state.busy)

const statusField = (state: SyncState, transfer: SyncTransfer | null): ReactNode => {
  const busy = state.busy && !transferShown(state)
  const error = state.error && !(transfer?.status === SyncTransferStatus.Failed && transfer.error === state.error)
  if (!busy && !error) {
    return null
  }
  return (
    <div role="status" className="col-span-2 flex flex-col gap-1">
      {busy && state.busy && (
        <span className={`flex items-center gap-2 ${SETTINGS_LABEL}`}>
          <Spinner size={11} className="text-tily-green" />
          {SYNC_OPERATION_LABELS[state.busy]}
        </span>
      )}
      {error && <span className="text-[12px] text-tily-error">{state.error}</span>}
    </div>
  )
}

const transferResult = (state: SyncState, transfer: SyncTransfer | null): ReactNode => {
  const failed = transfer?.status === SyncTransferStatus.Failed
  return (
    <span role="status" className={`text-[12px] empty:hidden ${failed ? 'text-tily-error' : 'text-tily-green-deep'}`}>
      {failed ? transfer.error : syncTransferResult(transfer, state)}
    </span>
  )
}

export function SyncSettingsSection({ title, unsaved }: SyncSettingsSectionProps) {
  const state = useSyncStore((store) => store.state)
  const transfer = useSyncStore((store) => store.transfer)
  const deviceName = state?.device?.name ?? ''
  const [name, setName] = useState(deviceName)
  const [seenDeviceName, setSeenDeviceName] = useState(deviceName)
  if (deviceName !== seenDeviceName) {
    setSeenDeviceName(deviceName)
    setName(deviceName)
  }

  useEffect(() => {
    requestSyncState()
  }, [])

  if (!state) {
    return (
      <SettingsPanel title={title} grid={false}>
        <p className={SETTINGS_HINT}>Lecture de l’état de la synchronisation…</p>
      </SettingsPanel>
    )
  }

  const busy = state.busy !== undefined || syncTransferPending(transfer)
  const transferButton = (action: SyncTransferAction, label: string, runningLabel: string, className: string, onClick: () => void) => (
    <SyncTransferButton label={label} runningLabel={runningLabel} running={syncTransferRunning(transfer, state, action)} disabled={busy} className={className} onClick={onClick} />
  )
  const trimmedName = name.trim()
  const nameValid = trimmedName.length > 0 && trimmedName.length <= NAME_MAX
  const renamable = !busy && nameValid && trimmedName !== deviceName
  const handleNameChange = (event: ChangeEvent<HTMLInputElement>) => setName(event.target.value)
  const handleRename = () => {
    if (renamable) {
      renameSyncDevice(trimmedName)
    }
  }
  const handleNameKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'Enter' && state.phase === SyncPhase.Ready) {
      event.preventDefault()
      handleRename()
    }
  }
  const handleActivate = () => requestSyncActivation(trimmedName, state.categories)
  const nameInput = (
    <input id={NAME_ID} type="text" className={SETTINGS_INPUT} value={name} maxLength={NAME_MAX} placeholder="Nom de Windows par défaut" autoComplete="off" spellCheck={false} data-sync-field="" onChange={handleNameChange} onKeyDown={handleNameKeyDown} />
  )
  const disconnectButton = (
    <button type="button" className={SYNC_SECONDARY} aria-disabled={busy} onClick={busy ? undefined : askDisconnect}>
      Se déconnecter
    </button>
  )

  const renderDisconnected = () => (
    <>
      <p className={`col-span-2 ${SETTINGS_LABEL}`}>{INTRO}</p>
      {state.disconnectReason === SyncDisconnectReason.Revoked && <p className={`col-span-2 ${SYNC_WARNING}`}>{SYNC_REVOKED_MESSAGE}</p>}
      {!state.device && (
        <SettingsField label="Nom de ce PC" htmlFor={NAME_ID} tip={NAME_TIP}>
          {nameInput}
        </SettingsField>
      )}
      <SyncCategoryFields categories={state.categories} />
      <div className={`col-span-2 ${SYNC_ACTIONS}`}>
        {state.device ? (
          <button type="button" className={SYNC_PRIMARY} aria-disabled={busy} onClick={busy ? undefined : connectSync}>
            Se reconnecter
          </button>
        ) : (
          <button type="button" className={SYNC_PRIMARY} aria-disabled={busy || trimmedName.length > NAME_MAX} onClick={busy ? undefined : handleActivate}>
            Activer la synchronisation
          </button>
        )}
      </div>
    </>
  )

  const renderConnecting = () => (
    <div className={`col-span-2 ${SYNC_ACTIONS}`}>
      <Spinner size={11} className="text-tily-green" />
      <span className={`${SETTINGS_LABEL} flex-1`}>Connexion à Google dans votre navigateur…</span>
      <button type="button" className={SYNC_SECONDARY} onClick={cancelSyncConnect}>
        Annuler
      </button>
    </div>
  )

  const renderJoin = () => (
    <>
      {accountField(state)}
      <SyncPairingField busy={busy} />
      <SyncPassphraseFields joining busy={busy} />
      <SyncRecoveryFields joining busy={busy} />
      <div className={`col-span-2 ${SYNC_ACTIONS}`}>
        <button type="button" className={SYNC_DANGER} aria-disabled={busy} data-tip="Efface les données de synchronisation du Drive, puis fait de ce PC le premier PC synchronisé." onClick={busy ? undefined : askReset}>
          Repartir de zéro
        </button>
        {disconnectButton}
      </div>
    </>
  )

  const renderRemoteMissing = () => (
    <>
      {accountField(state)}
      <div className={`col-span-2 ${SYNC_ACTIONS}`}>
        <button type="button" className={SYNC_PRIMARY} aria-disabled={busy} data-tip="Renvoie le registre des PC et la configuration de ce PC sur le Drive." onClick={busy ? undefined : republishSync}>
          Republier depuis ce PC
        </button>
        <button type="button" className={SYNC_DANGER} aria-disabled={busy} onClick={busy ? undefined : askReset}>
          Repartir de zéro
        </button>
        {disconnectButton}
      </div>
    </>
  )

  const renderPairing = () => (
    <>
      <SettingsField label="Empreinte de ce PC" tip={FINGERPRINT_TIP}>
        <span className={SYNC_FINGERPRINT}>{state.pairing?.fingerprint ?? state.device?.fingerprint ?? ''}</span>
      </SettingsField>
      <p className={`col-span-2 ${SETTINGS_LABEL}`}>Le PC appairé affiche le nom et l’empreinte de ce PC : vérifiez qu’elle est identique avant qu’il accepte.</p>
      <div className={`col-span-2 ${SYNC_ACTIONS}`}>
        <button type="button" className={SYNC_SECONDARY} onClick={cancelSyncPairing}>
          Annuler
        </button>
      </div>
    </>
  )

  const renderReady = () => (
    <>
      {accountField(state)}
      <SettingsField label="Nom de ce PC" htmlFor={NAME_ID} tip={NAME_TIP}>
        <span className="flex gap-1">
          {nameInput}
          <button type="button" className={`${SYNC_SECONDARY} shrink-0`} aria-disabled={!renamable} data-tip="Entrée" onClick={handleRename}>
            Renommer
          </button>
        </span>
      </SettingsField>
      <SettingsField label="Empreinte" tip={FINGERPRINT_TIP}>
        <span className="flex items-center gap-2">
          <Icon name={IconName.Key} className="shrink-0 text-tily-muted" />
          <span className={SYNC_FINGERPRINT}>{state.device?.fingerprint ?? ''}</span>
        </span>
      </SettingsField>
      <SettingsGroupTitle title="Envoi et réception" />
      <SyncCategoryFields categories={state.categories} mode={state.mode} />
      <SettingsField label="Configuration" tip={TRANSFER_TIP}>
        <span className={SYNC_ACTIONS}>
          {transferButton(SyncTransferAction.Send, 'Envoyer', 'Envoi…', SYNC_PRIMARY, send)}
          {transferButton(SyncTransferAction.Fetch, 'Récupérer', 'Récupération…', SYNC_SECONDARY, fetchSyncContent)}
        </span>
        {transferResult(state, transfer)}
        {unsaved && <span className={SYNC_WARNING}>{UNSAVED_DRAFT}</span>}
        <span className={SETTINGS_HINT}>{transferText(state)}</span>
      </SettingsField>
      {state.conflicts.length > 0 && (
        <SettingsField label="Conflit">
          <span className={SYNC_WARNING}>{conflictText(state.conflicts)}</span>
          <span className={SYNC_ACTIONS}>
            {transferButton(SyncTransferAction.Fetch, 'Récupérer', 'Récupération…', SYNC_SECONDARY, fetchSyncContent)}
            {transferButton(SyncTransferAction.ForceSend, 'Envoyer quand même', 'Envoi…', SYNC_DANGER, forceSend)}
          </span>
        </SettingsField>
      )}
      {(state.quarantined > 0 || state.quarantinedText > 0) && (
        <SettingsField label="Contenu reçu" tip={QUARANTINE_TIP}>
          {state.quarantined > 0 && (
            <>
              <span className={SETTINGS_LABEL}>{quarantineText(state.quarantined)}</span>
              <span>
                <button type="button" className={SYNC_SECONDARY} onClick={validateAllSyncContent}>
                  Valider les noms, notes et adresses pour Claude Code
                </button>
              </span>
            </>
          )}
          {state.quarantinedText > 0 && <span className={SETTINGS_HINT}>{quarantinedTextText(state.quarantinedText)}</span>}
        </SettingsField>
      )}
      <SettingsGroupTitle title="PC synchronisés" />
      <SyncDeviceList devices={state.devices} pairing={state.pairing} busy={busy} />
      {state.suggestRevokeAccess && (
        <SettingsField label="Accès Google" tip={REVOKE_TIP}>
          <span className={SYNC_ACTIONS}>
            <button type="button" className={SYNC_DANGER} aria-disabled={busy} onClick={busy ? undefined : revokeSyncAccess}>
              Révoquer l’accès Google de ce PC
            </button>
            <button type="button" className={SYNC_SECONDARY} onClick={openGooglePermissions}>
              Ouvrir les autorisations du compte Google
            </button>
          </span>
        </SettingsField>
      )}
      <SettingsGroupTitle title="Secours" />
      <SyncPassphraseFields joining={false} busy={busy} defined={state.passphrase} suggested={state.suggestPassphrase} />
      <SyncRecoveryFields joining={false} busy={busy} />
      <SettingsGroupTitle title="Dossiers et sauvegardes" />
      <SyncApprovedFolders folders={state.approvedFolders} />
      <SyncBackupList backups={state.backups} busy={busy} />
      <div className={`col-span-2 mt-2 ${SYNC_ACTIONS}`}>{disconnectButton}</div>
    </>
  )

  const renderPhase = () => {
    if (JOIN_PHASES.includes(state.phase)) {
      return renderJoin()
    }
    switch (state.phase) {
      case SyncPhase.Disconnected:
        return renderDisconnected()
      case SyncPhase.Connecting:
        return renderConnecting()
      case SyncPhase.RemoteMissing:
        return renderRemoteMissing()
      case SyncPhase.Pairing:
        return renderPairing()
      case SyncPhase.Ready:
        return renderReady()
      default:
        return null
    }
  }

  return (
    <SettingsPanel title={title} tip={PANEL_TIP}>
      <SyncAlertBanner />
      {phaseMessage(state.phase)}
      {statusField(state, transfer)}
      {renderPhase()}
    </SettingsPanel>
  )
}
