import { panesOf, type Tab, type Workspace } from '../model/session'

export interface SyncQuarantine {
  workspaces: string[]
  groups: string[]
  tabs: string[]
  workspaceNotes: string[]
  groupNotes: string[]
  textPanes: string[]
  urlPanes: string[]
}

export enum SyncNoteKind {
  Workspace = 'workspace',
  Group = 'group',
}

export const EMPTY_SYNC_QUARANTINE: SyncQuarantine = { workspaces: [], groups: [], tabs: [], workspaceNotes: [], groupNotes: [], textPanes: [], urlPanes: [] }

export const workspaceQuarantined = (workspace: Workspace, groupId: string | undefined, quarantine: SyncQuarantine): boolean =>
  quarantine.workspaces.includes(workspace.id) || (groupId !== undefined && quarantine.groups.includes(groupId))

export const noteQuarantined = (kind: SyncNoteKind, id: string, quarantine: SyncQuarantine): boolean =>
  (kind === SyncNoteKind.Workspace ? quarantine.workspaceNotes : quarantine.groupNotes).includes(id)

export const paneTextQuarantined = (id: string, quarantine: SyncQuarantine): boolean => quarantine.textPanes.includes(id)

export const paneUrlQuarantined = (id: string, quarantine: SyncQuarantine): boolean => quarantine.urlPanes.includes(id)

export const tabQuarantined = (tab: Tab, workspace: Workspace, groupId: string | undefined, quarantine: SyncQuarantine): boolean =>
  quarantine.tabs.includes(tab.id) ||
  workspaceQuarantined(workspace, groupId, quarantine) ||
  noteQuarantined(SyncNoteKind.Workspace, workspace.id, quarantine) ||
  (groupId !== undefined && noteQuarantined(SyncNoteKind.Group, groupId, quarantine)) ||
  panesOf(tab.tree).some((pane) => paneTextQuarantined(pane.id, quarantine) || paneUrlQuarantined(pane.id, quarantine))
