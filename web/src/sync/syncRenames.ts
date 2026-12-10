import { SyncReleaseKind } from '../bridge/syncMessages'
import { findWorkspace, type Session } from '../model/session'
import { findGroup } from '../model/workspaceGroups'
import { useSessionStore } from '../store/sessionStore'
import { releaseSyncQuarantine } from './syncActions'

type RenamedKind = SyncReleaseKind.Workspace | SyncReleaseKind.Tab | SyncReleaseKind.Group

const nameOf = (session: Session | null, kind: RenamedKind, id: string): string | undefined => {
  if (!session) {
    return undefined
  }
  switch (kind) {
    case SyncReleaseKind.Workspace:
      return findWorkspace(session, id)?.name
    case SyncReleaseKind.Group:
      return findGroup(session, id)?.name
    case SyncReleaseKind.Tab:
      return session.workspaces.flatMap((workspace) => workspace.tabs).find((tab) => tab.id === id)?.name
  }
}

export const renameReleasingQuarantine = (kind: RenamedKind, id: string, rename: () => void): void => {
  const before = nameOf(useSessionStore.getState().session, kind, id)
  rename()
  const after = nameOf(useSessionStore.getState().session, kind, id)
  if (after !== undefined && after !== before) {
    releaseSyncQuarantine(kind, id)
  }
}
