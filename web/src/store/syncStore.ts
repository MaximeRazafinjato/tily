import { create } from 'zustand'
import type { BrowserPending } from '../bridge/browserMessages'
import type { SyncAlert, SyncAlertKind, SyncDevice, SyncJoinReview, SyncPairingRequest, SyncPreview, SyncQuarantine, SyncRecoveryKeyFile, SyncRescue, SyncState } from '../bridge/syncMessages'
import { EMPTY_SYNC_QUARANTINE } from '../sync/syncQuarantine'
import type { SyncConfirmation } from '../sync/syncConfirmations'
import { nextSyncTransfer, withSyncFetchOutcome, type SyncTransfer } from '../sync/syncTransfer'
import type { SyncWarningRequest } from '../sync/syncWarnings'

interface SyncStoreState {
  state: SyncState | null
  recoveryKey: string | null
  recoveryKeyFile: SyncRecoveryKeyFile | null
  transfer: SyncTransfer | null
  pairingRequest: SyncPairingRequest | null
  preview: SyncPreview | null
  joinReview: SyncJoinReview | null
  quarantine: SyncQuarantine
  deviceNotices: SyncDevice[]
  alerts: SyncAlert[]
  warning: SyncWarningRequest | null
  rescue: SyncRescue | null
  confirmation: SyncConfirmation | null
  appliedAt: number | null
  pendingUrls: Record<string, BrowserPending>
  setState: (state: SyncState) => void
  setRecoveryKey: (recoveryKey: string | null) => void
  setRecoveryKeyFile: (recoveryKeyFile: SyncRecoveryKeyFile) => void
  setTransfer: (transfer: SyncTransfer) => void
  noteFetchOutcome: (outcome: string) => void
  setPairingRequest: (pairingRequest: SyncPairingRequest | null) => void
  setPreview: (preview: SyncPreview | null) => void
  setJoinReview: (joinReview: SyncJoinReview | null) => void
  setQuarantine: (quarantine: SyncQuarantine) => void
  addDeviceNotice: (device: SyncDevice) => void
  removeDeviceNotice: (id: string) => void
  addAlert: (alert: SyncAlert) => void
  removeAlert: (kind: SyncAlertKind) => void
  setWarning: (warning: SyncWarningRequest | null) => void
  setRescue: (rescue: SyncRescue | null) => void
  setConfirmation: (confirmation: SyncConfirmation | null) => void
  markApplied: () => void
  setPendingUrl: (pending: BrowserPending) => void
  forgetPendingUrl: (paneId: string) => void
}

export const useSyncStore = create<SyncStoreState>()((set) => ({
  state: null,
  recoveryKey: null,
  recoveryKeyFile: null,
  transfer: null,
  pairingRequest: null,
  preview: null,
  joinReview: null,
  quarantine: EMPTY_SYNC_QUARANTINE,
  deviceNotices: [],
  alerts: [],
  warning: null,
  rescue: null,
  confirmation: null,
  appliedAt: null,
  pendingUrls: {},
  setState: (state) => set((current) => ({ state, deviceNotices: state.deviceNotices, alerts: state.alerts, transfer: nextSyncTransfer(current.transfer, state) })),
  setRecoveryKey: (recoveryKey) => set({ recoveryKey, recoveryKeyFile: null }),
  setRecoveryKeyFile: (recoveryKeyFile) => set((current) => (current.recoveryKey ? { recoveryKeyFile } : current)),
  setTransfer: (transfer) => set({ transfer }),
  noteFetchOutcome: (outcome) => set((current) => ({ transfer: withSyncFetchOutcome(current.transfer, outcome) })),
  setPairingRequest: (pairingRequest) => set({ pairingRequest }),
  setPreview: (preview) => set({ preview }),
  setJoinReview: (joinReview) => set({ joinReview }),
  setQuarantine: (quarantine) => set({ quarantine }),
  addDeviceNotice: (device) => set((current) => ({ deviceNotices: [...current.deviceNotices.filter((notice) => notice.id !== device.id), device] })),
  removeDeviceNotice: (id) => set((current) => ({ deviceNotices: current.deviceNotices.filter((notice) => notice.id !== id) })),
  addAlert: (alert) => set((current) => (current.alerts.some((existing) => existing.kind === alert.kind) ? current : { alerts: [...current.alerts, alert] })),
  removeAlert: (kind) => set((current) => ({ alerts: current.alerts.filter((alert) => alert.kind !== kind) })),
  setWarning: (warning) => set({ warning }),
  setRescue: (rescue) => set({ rescue }),
  setConfirmation: (confirmation) => set({ confirmation }),
  markApplied: () => set({ appliedAt: Date.now() }),
  setPendingUrl: (pending) => set((current) => ({ pendingUrls: { ...current.pendingUrls, [pending.pane]: pending } })),
  forgetPendingUrl: (paneId) =>
    set((current) => {
      if (!(paneId in current.pendingUrls)) {
        return current
      }
      const { [paneId]: _removed, ...rest } = current.pendingUrls
      return { pendingUrls: rest }
    }),
}))

export const syncDialogOpen = (): boolean => {
  const { recoveryKey, pairingRequest, preview, joinReview, warning, rescue, confirmation } = useSyncStore.getState()
  return recoveryKey !== null || pairingRequest !== null || preview !== null || joinReview !== null || warning !== null || rescue !== null || confirmation !== null
}
