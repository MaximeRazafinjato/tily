import { bridge } from '../bridge/bridge'
import { PickTarget } from '../bridge/messages'
import { SyncApplyMode, SyncCategory, SyncPhase, SyncReleaseKind, type SyncAlertKind, type SyncMode, type SyncPreview, type SyncState, type SyncSuccessors } from '../bridge/syncMessages'
import { allPanes } from '../model/session'
import { useSessionStore } from '../store/sessionStore'
import { useSyncStore } from '../store/syncStore'
import { requestClose } from '../terminal/closeGuard'
import { NO_DISCONNECT_OPTIONS, SyncConfirmationKind, type SyncConfirmation, type SyncDisconnectOptions } from './syncConfirmations'
import type { SyncQuarantine } from './syncQuarantine'
import { startSyncTransfer, SyncTransferAction } from './syncTransfer'
import { effectiveSyncCategories, syncCategoryWarnings, SyncWarningKind } from './syncWarnings'

export const SYNC_FOLDER_FIELD = 'sync.approvedFolder'
const GOOGLE_PERMISSIONS_URL = 'https://myaccount.google.com/permissions'

const APPLY_TITLE = 'Appliquer la configuration reçue ?'
const REINSTATE_TITLE = 'Remettre la configuration du Drive ?'
const APPLY_LABEL = 'Arrêter et appliquer'
const RESTORE_TITLE = 'Restaurer cette configuration ?'
const RESTORE_LABEL = 'Arrêter et restaurer'

let previewAwaitingClose: string | null = null

const RELEASE_LISTS: Record<SyncReleaseKind, keyof SyncQuarantine> = {
  [SyncReleaseKind.Workspace]: 'workspaces',
  [SyncReleaseKind.Group]: 'groups',
  [SyncReleaseKind.Tab]: 'tabs',
  [SyncReleaseKind.WorkspaceNote]: 'workspaceNotes',
  [SyncReleaseKind.GroupNote]: 'groupNotes',
  [SyncReleaseKind.PaneText]: 'textPanes',
  [SyncReleaseKind.PaneUrl]: 'urlPanes',
}

const currentPaneIds = (): string[] => {
  const { session } = useSessionStore.getState()
  return session ? allPanes(session).map((pane) => pane.id) : []
}

export const requestSyncState = (): void => bridge.send({ type: 'sync.get' })

export const connectSync = (): void => bridge.send({ type: 'sync.connect' })

export const cancelSyncConnect = (): void => bridge.send({ type: 'sync.cancelConnect' })

export const requestSyncActivation = (name: string, categories: Record<SyncCategory, boolean>): void =>
  useSyncStore.getState().setWarning({ kind: SyncWarningKind.Activation, categories: effectiveSyncCategories(categories), name })

const activationWarningFollows = (state: SyncState): boolean => state.phase === SyncPhase.Disconnected && !state.device

export const changeSyncCategories = (categories: Record<SyncCategory, boolean>): void => {
  const store = useSyncStore.getState()
  const { state } = store
  const next = effectiveSyncCategories(categories)
  if (state && !activationWarningFollows(state) && syncCategoryWarnings(state.categories, next).length > 0) {
    store.setWarning({ kind: SyncWarningKind.Categories, categories: next })
    return
  }
  bridge.send({ type: 'sync.setCategories', categories: next })
}

export const confirmSyncWarning = (): void => {
  const store = useSyncStore.getState()
  const { warning } = store
  if (!warning) {
    return
  }
  store.setWarning(null)
  bridge.send({ type: 'sync.setCategories', categories: warning.categories })
  if (warning.kind !== SyncWarningKind.Activation) {
    return
  }
  if (!store.state?.account) {
    connectSync()
  }
  bridge.send({ type: 'sync.activate', name: warning.name ?? '' })
}

export const dismissSyncWarning = (): void => useSyncStore.getState().setWarning(null)

export const setSyncMode = (mode: SyncMode): void => bridge.send({ type: 'sync.setMode', mode })

export const renameSyncDevice = (name: string): void => bridge.send({ type: 'sync.rename', name })

export const sendSyncContent = (confirmed = false): void => {
  useSyncStore.getState().setTransfer(startSyncTransfer(confirmed ? SyncTransferAction.ForceSend : SyncTransferAction.Send))
  bridge.send({ type: 'sync.send', confirmed })
}

export const fetchSyncContent = (): void => {
  useSyncStore.getState().setTransfer(startSyncTransfer(SyncTransferAction.Fetch))
  bridge.send({ type: 'sync.receive' })
}

export const republishSync = (): void => bridge.send({ type: 'sync.republish' })

export const syncPreviewTitle = ({ reinstate }: SyncPreview): string => (reinstate ? REINSTATE_TITLE : APPLY_TITLE)

const panesClosedBy = (preview: SyncPreview, mode: SyncApplyMode): string[] =>
  mode === SyncApplyMode.Merge ? (preview.merge?.closedPanes ?? []) : currentPaneIds()

export const acceptSyncPreview = (validate: boolean, mode: SyncApplyMode): void => {
  const store = useSyncStore.getState()
  const { preview } = store
  if (!preview) {
    return
  }
  store.setPreview(null)
  const accept = (): void => bridge.send({ type: 'sync.accept', id: preview.id, validate, mode })
  if (!preview.session) {
    accept()
    return
  }
  previewAwaitingClose = preview.id
  const proceed = (): void => {
    previewAwaitingClose = null
    accept()
  }
  const cancelled = (): void => {
    const stillAwaiting = previewAwaitingClose === preview.id
    previewAwaitingClose = null
    const current = useSyncStore.getState()
    if (stillAwaiting && current.preview === null) {
      current.setPreview(preview)
    }
  }
  requestClose(syncPreviewTitle(preview), panesClosedBy(preview, mode), proceed, APPLY_LABEL, cancelled)
}

export const forgetPreviewAwaitingClose = (id?: string): void => {
  if (id === undefined || previewAwaitingClose === id) {
    previewAwaitingClose = null
  }
}

export const rejectSyncPreview = (): void => {
  const store = useSyncStore.getState()
  const { preview } = store
  if (!preview) {
    return
  }
  store.setPreview(null)
  bridge.send({ type: 'sync.reject', id: preview.id })
}

export const startSyncPairing = (): void => bridge.send({ type: 'sync.pairingStart' })

export const cancelSyncPairing = (): void => bridge.send({ type: 'sync.pairingCancel' })

export const joinSyncByCode = (code: string): void => bridge.send({ type: 'sync.pairingJoin', code })

export const answerSyncPairing = (confirmed: boolean): void => {
  const store = useSyncStore.getState()
  const { pairingRequest } = store
  if (!pairingRequest) {
    return
  }
  store.setPairingRequest(null)
  bridge.send({ type: 'sync.pairingConfirm', id: pairingRequest.id, confirmed })
}

export const setSyncPassphrase = (passphrase: string): void => bridge.send({ type: 'sync.passphraseSet', passphrase })

export const joinSyncByPassphrase = (passphrase: string): void => bridge.send({ type: 'sync.passphraseJoin', passphrase })

export const joinSyncByRecoveryKey = (recoveryKey: string): void => bridge.send({ type: 'sync.recoveryJoin', recoveryKey })

export const answerSyncJoinReview = (confirmed: boolean): void => {
  const store = useSyncStore.getState()
  if (!store.joinReview) {
    return
  }
  store.setJoinReview(null)
  bridge.send({ type: 'sync.joinConfirm', confirmed })
}

export const copySyncRecoveryKey = (): void => {
  const { recoveryKey } = useSyncStore.getState()
  if (recoveryKey) {
    bridge.send({ type: 'sync.copyRecoveryKey', recoveryKey })
  }
}

export const saveSyncRecoveryKey = (): void => {
  const { recoveryKey } = useSyncStore.getState()
  if (recoveryKey) {
    bridge.send({ type: 'sync.saveRecoveryKey', recoveryKey })
  }
}

export const closeSyncRecoveryKey = (): void => useSyncStore.getState().setRecoveryKey(null)

export const acknowledgeSyncDevice = (id: string): void => {
  useSyncStore.getState().removeDeviceNotice(id)
  bridge.send({ type: 'sync.acknowledgeDevice', id })
}

export const dismissSyncAlert = (kind: SyncAlertKind): void => {
  useSyncStore.getState().removeAlert(kind)
  bridge.send({ type: 'sync.dismissAlert', kind })
}

export const revokeSyncAccess = (): void => bridge.send({ type: 'sync.revokeAccess' })

export const openGooglePermissions = (): void => bridge.send({ type: 'link.open', url: GOOGLE_PERMISSIONS_URL })

export const askSyncConfirmation = (confirmation: SyncConfirmation): void => useSyncStore.getState().setConfirmation(confirmation)

export const cancelSyncConfirmation = (): void => useSyncStore.getState().setConfirmation(null)

const runConfirmation = ({ kind, id }: SyncConfirmation, options: SyncDisconnectOptions): void => {
  switch (kind) {
    case SyncConfirmationKind.RemoveDevice:
      if (id) {
        bridge.send({ type: 'sync.removeDevice', id })
      }
      return
    case SyncConfirmationKind.Reset:
      bridge.send({ type: 'sync.reset' })
      return
    case SyncConfirmationKind.Disconnect:
      bridge.send({ type: 'sync.disconnect', erase: options.erase, removeThisPc: options.removeThisPc })
      return
    case SyncConfirmationKind.Restore:
      if (id) {
        requestClose(RESTORE_TITLE, currentPaneIds(), () => bridge.send({ type: 'sync.restore', id }), RESTORE_LABEL)
      }
      return
    case SyncConfirmationKind.RenewRecoveryKey:
      bridge.send({ type: 'sync.recoveryRenew' })
  }
}

export const confirmSyncConfirmation = (options: SyncDisconnectOptions = NO_DISCONNECT_OPTIONS): void => {
  const store = useSyncStore.getState()
  const { confirmation } = store
  if (!confirmation) {
    return
  }
  store.setConfirmation(null)
  runConfirmation(confirmation, options)
}

export const releaseSyncQuarantine = (kind: SyncReleaseKind, id: string): void => {
  if (useSyncStore.getState().quarantine[RELEASE_LISTS[kind]].includes(id)) {
    bridge.send({ type: 'sync.release', kind, id })
  }
}

export const inheritSyncQuarantine = (successors: SyncSuccessors): void => {
  const { quarantine } = useSyncStore.getState()
  const inherited: SyncSuccessors = {}
  for (const kind of Object.values(SyncReleaseKind)) {
    const quarantined = Object.entries(successors[kind] ?? {}).filter(([previous]) => quarantine[RELEASE_LISTS[kind]].includes(previous))
    if (quarantined.length > 0) {
      inherited[kind] = Object.fromEntries(quarantined)
    }
  }
  if (Object.keys(inherited).length > 0) {
    bridge.send({ type: 'sync.inherit', successors: inherited })
  }
}

export const validateAllSyncContent = (): void => bridge.send({ type: 'sync.validateAll' })

export const pickSyncFolder = (): void => bridge.send({ type: 'dialog.pick', field: SYNC_FOLDER_FIELD, target: PickTarget.Folder })

export const approveSyncFolder = (path: string): void => bridge.send({ type: 'sync.approveFolder', path })

export const forgetSyncFolder = (path: string): void => bridge.send({ type: 'sync.forgetFolder', path })
