import { SyncReleaseKind, type SyncSuccessors } from '../bridge/syncMessages'
import { panesOf, type ClonedTab, type PaneEdge, type Session } from '../model/session'
import { useSessionStore } from '../store/sessionStore'
import { inheritSyncQuarantine } from './syncActions'

const tabSuccessors = ({ sourceTabId, tab }: ClonedTab): SyncSuccessors => ({ [SyncReleaseKind.Tab]: { [sourceTabId]: tab.id } })

export const inheritReopenedTabQuarantine = (cloned: ClonedTab): void =>
  inheritSyncQuarantine({ ...tabSuccessors(cloned), [SyncReleaseKind.PaneText]: cloned.paneIds })

export const inheritDuplicatedTabQuarantine = (cloned: ClonedTab): void => inheritSyncQuarantine(tabSuccessors(cloned))

const inheritMergedNoteQuarantine = (session: Session | null, tabId: string, destinationId: string | undefined): void => {
  const source = session?.workspaces.find((workspace) => workspace.tabs.some((tab) => tab.id === tabId))
  if (!source || !destinationId || source.id === destinationId || source.tabs.length !== 1 || !source.note || source.linkedNote) {
    return
  }
  inheritSyncQuarantine({ [SyncReleaseKind.WorkspaceNote]: { [source.id]: destinationId } })
}

export const moveTabKeepingQuarantine = (tabId: string, workspaceId: string, beforeTabId?: string): void => {
  const store = useSessionStore.getState()
  inheritMergedNoteQuarantine(store.session, tabId, workspaceId)
  store.moveTab(tabId, workspaceId, beforeTabId)
}

export const moveTabIntoPaneKeepingQuarantine = (tabId: string, paneId: string, edge: PaneEdge): void => {
  const store = useSessionStore.getState()
  const destination = store.session?.workspaces.find((workspace) => workspace.tabs.some((tab) => panesOf(tab.tree).some((pane) => pane.id === paneId)))
  inheritMergedNoteQuarantine(store.session, tabId, destination?.id)
  store.moveTabIntoPane(tabId, paneId, edge)
}
