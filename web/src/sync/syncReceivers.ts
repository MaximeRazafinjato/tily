import { bridge } from '../bridge/bridge'
import type { BrowserPending } from '../bridge/browserMessages'
import type { SyncAlertKind, SyncCategory, SyncDevice, SyncJoinReview, SyncPairingRequest, SyncPreview, SyncQuarantine, SyncRecoveryKeyFile, SyncRescue, SyncState } from '../bridge/syncMessages'
import type { Session } from '../model/session'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { useSyncStore } from '../store/syncStore'
import { isDetachedWindow } from '../store/windowStore'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { primeSessionText, saveReceivedText } from '../terminal/textPersistence'
import { forgetPreviewAwaitingClose } from './syncActions'
import { EMPTY_SYNC_QUARANTINE } from './syncQuarantine'
import { SYNC_CATEGORY_LABELS } from './syncWarnings'

const APPLY_FAILED = 'La configuration reçue n’a pas pu être chargée : rien n’a été remplacé.'

let startsHeld = false
let rescueRestorePending = false

export interface SyncHello {
  syncQuarantine?: SyncQuarantine
  syncRescue?: SyncRescue
  holdTerminals?: boolean
}

const releaseHeldStarts = (): void => {
  rescueRestorePending = false
  if (startsHeld) {
    startsHeld = false
    terminalRegistry.releaseStarts()
  }
}

export const receiveSyncHello = ({ syncQuarantine, syncRescue, holdTerminals }: SyncHello): void => {
  const store = useSyncStore.getState()
  store.setQuarantine(syncQuarantine ?? EMPTY_SYNC_QUARANTINE)
  store.setRescue(syncRescue ?? null)
  if (holdTerminals && syncRescue && !startsHeld) {
    startsHeld = true
    terminalRegistry.holdStarts()
  }
}

export const answerSyncRescue = (confirmed: boolean): void => {
  const store = useSyncStore.getState()
  if (!store.rescue) {
    return
  }
  store.setRescue(null)
  bridge.send({ type: 'sync.rescue', confirmed })
  if (confirmed) {
    rescueRestorePending = true
    return
  }
  releaseHeldStarts()
}

export const receiveSyncState = (state: SyncState): void => useSyncStore.getState().setState(state)

export const receiveSyncRescueFailed = (message: string): void => {
  releaseHeldStarts()
  useHostStore.getState().setStatus(message, StatusLevel.Warning)
}

export const receiveSyncRecoveryKey = (key: string): void => useSyncStore.getState().setRecoveryKey(key)

export const receiveSyncRecoveryKeySaved = (recoveryKeyFile: SyncRecoveryKeyFile): void => useSyncStore.getState().setRecoveryKeyFile(recoveryKeyFile)

export const receiveSyncPairingRequest = (request: SyncPairingRequest): void => useSyncStore.getState().setPairingRequest(request)

export const receiveSyncJoinReview = (review: SyncJoinReview): void => useSyncStore.getState().setJoinReview(review)

export const receiveSyncPreview = (preview: SyncPreview): void => {
  forgetPreviewAwaitingClose()
  useSyncStore.getState().setPreview(preview)
  useSyncStore.getState().noteFetchOutcome('Configuration du Drive à examiner dans l’aperçu.')
}

export const receiveSyncPreviewClosed = (id: string): void => {
  forgetPreviewAwaitingClose(id)
  const store = useSyncStore.getState()
  if (store.preview?.id === id) {
    store.setPreview(null)
  }
}

const textOfNewPanes = (text: Record<string, string>): Record<string, string> =>
  Object.fromEntries(Object.entries(text).filter(([paneId]) => !terminalRegistry.get(paneId)))

const replaceSession = (session: Session, text: Record<string, string>): boolean => {
  const previous = useSessionStore.getState().session
  try {
    primeSessionText(session, text)
    useSessionStore.getState().load(session)
    return true
  } catch {
    return useSessionStore.getState().session !== previous
  }
}

export const receiveSyncApplySession = (request: number, session: Session, text: Record<string, string>, restore: boolean): void => {
  if (isDetachedWindow()) {
    return
  }
  const receivedText = textOfNewPanes(text)
  const replaced = replaceSession(session, receivedText)
  if (restore && rescueRestorePending) {
    releaseHeldStarts()
  }
  if (!replaced) {
    bridge.send({ type: 'sync.applyFailed', request, message: APPLY_FAILED })
    return
  }
  bridge.send({ type: 'sync.sessionApplied', request })
  saveReceivedText(receivedText)
}

const appliedStatus = (categories: SyncCategory[]): string =>
  categories.length > 0 ? `Configuration appliquée : ${categories.map((category) => SYNC_CATEGORY_LABELS[category]).join(', ')}.` : 'Configuration reçue : rien à appliquer.'

export const receiveSyncApplied = (categories: SyncCategory[], warnings: string[], message?: string): void => {
  useSyncStore.getState().markApplied()
  const outcome = message ?? appliedStatus(categories)
  useSyncStore.getState().noteFetchOutcome(outcome)
  const status = [outcome, ...warnings].join(' ')
  useHostStore.getState().setStatus(status, warnings.length > 0 ? StatusLevel.Warning : StatusLevel.Info)
}

export const receiveSyncQuarantine = (quarantine: SyncQuarantine): void => useSyncStore.getState().setQuarantine(quarantine)

export const receiveSyncDeviceAdded = (device: SyncDevice): void => useSyncStore.getState().addDeviceNotice(device)

export const receiveSyncAlert = (kind: SyncAlertKind): void => useSyncStore.getState().addAlert({ kind, at: new Date().toISOString() })

export const receiveSyncWarning = (message: string): void => useHostStore.getState().setStatus(message, StatusLevel.Warning)

export const receiveSyncPendingUrl = (pending: BrowserPending): void => useSyncStore.getState().setPendingUrl(pending)
