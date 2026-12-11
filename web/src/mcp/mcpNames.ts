import type { Session, Tab, Workspace } from '../model/session'
import { workspaceQuarantined, type SyncQuarantine } from '../sync/syncQuarantine'

export interface McpNamedPlace {
  workspace: Workspace
  tab: Tab
}

const positionOf = <T extends { id: string }>(items: T[], id: string): number => items.findIndex((item) => item.id === id) + 1

export const mcpWorkspaceName = (session: Session, workspace: Workspace, quarantine: SyncQuarantine): string =>
  workspaceQuarantined(workspace, workspace.group, quarantine) ? `Workspace ${positionOf(session.workspaces, workspace.id)}` : workspace.name

export const mcpTabName = (workspace: Workspace, tab: Tab, quarantine: SyncQuarantine): string =>
  quarantine.tabs.includes(tab.id) ? `Onglet ${positionOf(workspace.tabs, tab.id)}` : tab.name

export const mcpLocationOf = (session: Session, place: McpNamedPlace, quarantine: SyncQuarantine): string =>
  `${mcpWorkspaceName(session, place.workspace, quarantine)} › ${mcpTabName(place.workspace, place.tab, quarantine)}`
