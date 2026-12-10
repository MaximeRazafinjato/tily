import { openColorDialog } from '../appearance/appearanceActions'
import { focusActivePane } from '../explorer/fileExplorerActions'
import { createWorkspaceGroup, DEFAULT_SHELL, type Session } from '../model/session'
import { findGroup, groupMembers, groupOfWorkspace, nextGroupName } from '../model/workspaceGroups'
import { openWorkspaceNotes } from '../panel/rightPanel'
import { useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { RenameOrigin, useUiStore } from '../store/uiStore'
import { SyncReleaseKind } from '../bridge/syncMessages'
import { renameReleasingQuarantine } from '../sync/syncRenames'
import {
  createGroupWithIn,
  dissolveGroupIn,
  joinGroupIn,
  leaveGroupIn,
  moveGroupBeforeIn,
  moveGroupIn,
  renameGroupIn,
  setGroupColorIn,
  setGroupNoteIn,
  setGroupsCollapsedIn,
  toggleGroupIn,
} from '../store/workspaceGroups'

const GROUP_NOTE_SELECTOR = '[data-group-note]'

const change = (mutate: (draft: Session) => void): void => useSessionStore.getState().change(mutate)

const currentSession = (): Session | null => useSessionStore.getState().session

export const toggleGroup = (groupId: string): void => change((draft) => toggleGroupIn(draft, groupId))

export const setGroupsCollapsed = (collapsed: boolean): void => change((draft) => setGroupsCollapsedIn(draft, collapsed))

export const startRenameGroup = (groupId: string): void => {
  const { session, toggleSidebar } = useSessionStore.getState()
  if (session?.sidebarCollapsed) {
    toggleSidebar()
  }
  useUiStore.getState().startRenamingGroup(groupId)
}

const finishRenameGroup = (): void => {
  useUiStore.getState().stopRenamingGroup()
  focusActivePane()
}

export const commitRenameGroup = (name: string): void => {
  const { renamingGroupId } = useUiStore.getState()
  if (renamingGroupId) {
    renameReleasingQuarantine(SyncReleaseKind.Group, renamingGroupId, () => change((draft) => renameGroupIn(draft, renamingGroupId, name)))
  }
  finishRenameGroup()
}

export const cancelRenameGroup = finishRenameGroup

export const createGroupWith = (workspaceId: string): void => {
  const session = currentSession()
  if (!session) {
    return
  }
  const group = createWorkspaceGroup(nextGroupName(session))
  change((draft) => createGroupWithIn(draft, workspaceId, group))
  startRenameGroup(group.id)
}

export const joinGroup = (workspaceId: string, groupId: string): void => change((draft) => joinGroupIn(draft, workspaceId, groupId))

export const leaveGroup = (workspaceId: string): void => change((draft) => leaveGroupIn(draft, workspaceId))

export const moveGroup = (groupId: string, offset: number): void => change((draft) => moveGroupIn(draft, groupId, offset))

export const moveGroupBefore = (groupId: string, beforeWorkspaceId?: string): void => change((draft) => moveGroupBeforeIn(draft, groupId, beforeWorkspaceId))

export const dissolveGroup = (groupId: string): void => {
  const session = currentSession()
  const group = session ? findGroup(session, groupId) : undefined
  change((draft) => dissolveGroupIn(draft, groupId))
  if (group) {
    useHostStore.getState().setStatus(`Groupe « ${group.name} » dissous : ses workspaces restent ouverts.`)
  }
}

export const setGroupColor = (groupId: string, color: string | undefined): void => change((draft) => setGroupColorIn(draft, groupId, color))

export const setGroupNote = (groupId: string, note: string): void => change((draft) => setGroupNoteIn(draft, groupId, note))

export const openGroupColor = (groupId: string): void => openColorDialog({ groupId })

export const newWorkspaceInGroup = (groupId: string): void => {
  const { session, newWorkspace } = useSessionStore.getState()
  if (!session || !findGroup(session, groupId)) {
    return
  }
  const workspaceId = newWorkspace(`Workspace ${session.workspaces.length + 1}`, useHostStore.getState().home, DEFAULT_SHELL)
  joinGroup(workspaceId, groupId)
  useUiStore.getState().startRenamingWorkspace(workspaceId, RenameOrigin.Panel)
}

export const openGroupNotes = (groupId: string): void => {
  const session = currentSession()
  if (!session) {
    return
  }
  const memberId = groupOfWorkspace(session, session.active)?.id === groupId ? session.active : groupMembers(session, groupId)[0]?.id
  if (!memberId) {
    return
  }
  useUiStore.getState().requestGroupNote(groupId)
  openWorkspaceNotes(memberId)
  requestAnimationFrame(() =>
    requestAnimationFrame(() => {
      document.querySelector<HTMLTextAreaElement>(GROUP_NOTE_SELECTOR)?.focus()
      useUiStore.getState().requestGroupNote(null)
    }),
  )
}
