import type { Session } from '../model/session'
import type { SyncNoteKind, SyncQuarantine } from '../sync/syncQuarantine'

export type { SyncQuarantine } from '../sync/syncQuarantine'

export enum SyncCategory {
  Preferences = 'preferences',
  Shortcuts = 'shortcuts',
  Session = 'session',
  Addresses = 'addresses',
  Notes = 'notes',
  Text = 'text',
}

export enum SyncMode {
  Manual = 'manual',
  Automatic = 'automatic',
}

export enum SyncPhase {
  Unavailable = 'unavailable',
  Disconnected = 'disconnected',
  Connecting = 'connecting',
  NeedsPairing = 'needsPairing',
  Pairing = 'pairing',
  Ready = 'ready',
  RemoteMissing = 'remoteMissing',
  Removed = 'removed',
  KeysLost = 'keysLost',
  Diverged = 'diverged',
}

export enum SyncOperation {
  Sending = 'sending',
  Receiving = 'receiving',
  Applying = 'applying',
  Pairing = 'pairing',
  Rotating = 'rotating',
  Disconnecting = 'disconnecting',
  Republishing = 'republishing',
}

export enum SyncReleaseKind {
  Workspace = 'workspace',
  Group = 'group',
  Tab = 'tab',
  WorkspaceNote = 'workspaceNote',
  GroupNote = 'groupNote',
  PaneText = 'paneText',
  PaneUrl = 'paneUrl',
}

export type SyncSuccessors = Partial<Record<SyncReleaseKind, Record<string, string>>>

export enum SyncJoinMethod {
  Code = 'code',
  Passphrase = 'passphrase',
  Recovery = 'recovery',
}

export enum SyncAlertKind {
  Diverged = 'diverged',
  StaleKey = 'staleKey',
}

export enum SyncDisconnectReason {
  Revoked = 'revoked',
}

export enum SyncApplyMode {
  Replace = 'replace',
  Merge = 'merge',
}

export enum SyncPreviewNameKind {
  Workspace = 'workspace',
  Group = 'group',
  Tab = 'tab',
}

export interface SyncDevice {
  id: string
  name: string
  fingerprint: string
  addedAt?: string
  method?: SyncJoinMethod
  current?: boolean
}

export interface SyncBackup {
  id: string
  at: string
  reason: string
  categories: SyncCategory[]
  textOmitted?: boolean
}

export interface SyncAlert {
  kind: SyncAlertKind
  at: string
}

export interface SyncAccount {
  email?: string
  name?: string
}

export interface SyncPairingState {
  code?: string
  expiresAt?: string
  fingerprint?: string
}

export interface SyncState {
  phase: SyncPhase
  busy?: SyncOperation
  error?: string
  fakeDrive: boolean
  disconnectReason?: SyncDisconnectReason
  account?: SyncAccount
  enabled: boolean
  mode: SyncMode
  categories: Record<SyncCategory, boolean>
  device?: SyncDevice
  devices: SyncDevice[]
  deviceNotices: SyncDevice[]
  passphrase: boolean
  suggestPassphrase?: boolean
  suggestRevokeAccess?: boolean
  lastSent?: string
  lastReceived?: string
  conflicts: SyncCategory[]
  alerts: SyncAlert[]
  backups: SyncBackup[]
  approvedFolders: string[]
  quarantined: number
  quarantinedText: number
  detachedWindows: number
  pairing?: SyncPairingState
}

export interface SyncPreviewSource {
  name: string
  fingerprint: string
}

export interface SyncPreviewChange {
  key: string
  before?: string
  after?: string
}

export interface SyncPreviewCategory {
  category: SyncCategory
  version: number
  changes: SyncPreviewChange[]
  omitted?: number
}

export interface SyncPreviewCount {
  before: number
  after: number
}

export interface SyncPreviewRename {
  kind: SyncPreviewNameKind
  before: string
  after: string
}

export interface SyncPreviewPath {
  shown: string
  reason: string
}

export interface SyncPreviewSession {
  workspaces: SyncPreviewCount
  tabs: SyncPreviewCount
  panes: SyncPreviewCount
  browserPanes: SyncPreviewCount
  renames: SyncPreviewRename[]
  added: string[]
  removed: string[]
  replaced: string[]
  rewrittenPaths: SyncPreviewPath[]
  closedPanes: string[]
  runningPanes: number
  notesKept: number
  detachedWindows: number
}

export interface SyncPreviewNote {
  kind: SyncNoteKind
  name: string
  text: string
  length: number
}

export interface SyncPreviewText {
  pane: string
  lines: string
  bytes: number
}

export interface SyncPreviewAddresses {
  panes: number
  hosts: string[]
}

export interface SyncPreview {
  id: string
  from: SyncPreviewSource
  automatic: boolean
  categories: SyncPreviewCategory[]
  session?: SyncPreviewSession
  merge?: SyncPreviewSession
  mergeRefused?: string
  mode: SyncApplyMode
  reinstate: boolean
  notes: SyncPreviewNote[]
  text: SyncPreviewText[]
  addresses?: SyncPreviewAddresses
  conflicts: SyncCategory[]
  warnings: string[]
}

export interface SyncRemoval {
  name: string
  at: string
}

export interface SyncJoinReview {
  method: SyncJoinMethod
  devices: SyncDevice[]
  removals: SyncRemoval[]
}

export interface SyncPairingRequest {
  id: string
  name: string
  fingerprint: string
}

export interface SyncRecoveryKeyFile {
  saved: boolean
  message: string
}

export interface SyncRescue {
  backup: string
  at: string
}

export type SyncHostMessage =
  | ({ type: 'sync.state' } & SyncState)
  | { type: 'sync.recoveryKey'; key: string }
  | ({ type: 'sync.recoveryKeySaved' } & SyncRecoveryKeyFile)
  | ({ type: 'sync.pairingRequest' } & SyncPairingRequest)
  | { type: 'sync.joinReview'; review: SyncJoinReview }
  | { type: 'sync.preview'; preview: SyncPreview }
  | { type: 'sync.previewClosed'; id: string }
  | { type: 'sync.applySession'; request: number; session: Session; text: Record<string, string>; restore: boolean }
  | { type: 'sync.applied'; categories: SyncCategory[]; warnings: string[]; message?: string }
  | { type: 'sync.rescueFailed'; message: string }
  | { type: 'sync.quarantine'; quarantine: SyncQuarantine }
  | { type: 'sync.deviceAdded'; device: SyncDevice }
  | { type: 'sync.alert'; kind: SyncAlertKind }
  | { type: 'sync.warning'; message: string }

export type SyncWebMessage =
  | { type: 'sync.get' }
  | { type: 'sync.connect' }
  | { type: 'sync.cancelConnect' }
  | { type: 'sync.activate'; name: string }
  | { type: 'sync.reset' }
  | { type: 'sync.republish' }
  | { type: 'sync.setMode'; mode: SyncMode }
  | { type: 'sync.setCategories'; categories: Record<SyncCategory, boolean> }
  | { type: 'sync.rename'; name: string }
  | { type: 'sync.send'; confirmed?: boolean }
  | { type: 'sync.receive' }
  | { type: 'sync.accept'; id: string; validate: boolean; mode: SyncApplyMode }
  | { type: 'sync.reject'; id: string }
  | { type: 'sync.sessionApplied'; request: number }
  | { type: 'sync.applyFailed'; request: number; message: string }
  | { type: 'sync.pairingStart' }
  | { type: 'sync.pairingConfirm'; id: string; confirmed: boolean }
  | { type: 'sync.pairingJoin'; code: string }
  | { type: 'sync.pairingCancel' }
  | { type: 'sync.passphraseSet'; passphrase: string }
  | { type: 'sync.passphraseJoin'; passphrase: string }
  | { type: 'sync.recoveryJoin'; recoveryKey: string }
  | { type: 'sync.recoveryRenew' }
  | { type: 'sync.copyRecoveryKey'; recoveryKey: string }
  | { type: 'sync.saveRecoveryKey'; recoveryKey: string }
  | { type: 'sync.joinConfirm'; confirmed: boolean }
  | { type: 'sync.removeDevice'; id: string }
  | { type: 'sync.acknowledgeDevice'; id: string }
  | { type: 'sync.dismissAlert'; kind: SyncAlertKind }
  | { type: 'sync.revokeAccess' }
  | { type: 'sync.restore'; id: string }
  | { type: 'sync.rescue'; confirmed: boolean }
  | { type: 'sync.disconnect'; erase: boolean; removeThisPc: boolean }
  | { type: 'sync.release'; kind: SyncReleaseKind; id: string }
  | { type: 'sync.inherit'; successors: SyncSuccessors }
  | { type: 'sync.validateAll' }
  | { type: 'sync.approveFolder'; path: string }
  | { type: 'sync.forgetFolder'; path: string }
