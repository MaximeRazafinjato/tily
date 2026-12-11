import { SyncOperation, SyncPhase, type SyncState } from '../bridge/syncMessages'

export enum SyncTransferAction {
  Send = 'send',
  ForceSend = 'forceSend',
  Fetch = 'fetch',
}

export enum SyncTransferStatus {
  Waiting = 'waiting',
  Running = 'running',
  Succeeded = 'succeeded',
  Failed = 'failed',
}

export interface SyncTransfer {
  action: SyncTransferAction
  status: SyncTransferStatus
  error?: string
  outcome?: string
  finishedAt?: number
}

const timeFormat = new Intl.DateTimeFormat('fr-FR', { timeStyle: 'short' })

const OPERATIONS: Record<SyncTransferAction, SyncOperation> = {
  [SyncTransferAction.Send]: SyncOperation.Sending,
  [SyncTransferAction.ForceSend]: SyncOperation.Sending,
  [SyncTransferAction.Fetch]: SyncOperation.Receiving,
}

export const withSyncFetchOutcome = (transfer: SyncTransfer | null, outcome: string): SyncTransfer | null =>
  transfer?.action === SyncTransferAction.Fetch ? { ...transfer, outcome } : transfer

export const syncTransferOperation = (action: SyncTransferAction): SyncOperation => OPERATIONS[action]

export const syncTransferPending = (transfer: SyncTransfer | null): boolean => transfer?.status === SyncTransferStatus.Waiting || transfer?.status === SyncTransferStatus.Running

export const startSyncTransfer = (action: SyncTransferAction): SyncTransfer => ({ action, status: SyncTransferStatus.Waiting })

export const nextSyncTransfer = (transfer: SyncTransfer | null, state: SyncState): SyncTransfer | null => {
  if (!transfer || state.phase !== SyncPhase.Ready) {
    return null
  }
  if (state.busy === syncTransferOperation(transfer.action)) {
    return { ...transfer, status: SyncTransferStatus.Running, error: undefined }
  }
  if (state.busy !== undefined || !syncTransferPending(transfer)) {
    return transfer
  }
  return state.error ? { ...transfer, status: SyncTransferStatus.Failed, error: state.error, finishedAt: Date.now() } : { ...transfer, status: SyncTransferStatus.Succeeded, finishedAt: Date.now() }
}

export const syncTransferRunning = (transfer: SyncTransfer | null, state: SyncState, action: SyncTransferAction): boolean => {
  if (transfer && syncTransferPending(transfer)) {
    return transfer.action === action
  }
  return action !== SyncTransferAction.ForceSend && state.busy === syncTransferOperation(action)
}

export const syncTransferResult = (transfer: SyncTransfer | null, state: SyncState): string | null => {
  if (transfer?.status !== SyncTransferStatus.Succeeded) {
    return null
  }
  const time = timeFormat.format(transfer.finishedAt)
  if (transfer.action === SyncTransferAction.Fetch) {
    return transfer.outcome ?? `Récupération terminée à ${time}.`
  }
  return state.conflicts.length > 0 ? `Envoi terminé à ${time}, sauf les catégories en conflit.` : `Configuration envoyée à ${time}.`
}
