import { createGroupWith, dissolveGroup, joinGroup, leaveGroup, moveGroup, newWorkspaceInGroup, openGroupColor, openGroupNotes, startRenameGroup } from '../groups/workspaceGroupActions'
import type { Session } from '../model/session'
import { findGroup, groupBounds, groupMembers } from '../model/workspaceGroups'
import { closeGroupKeepingText } from '../terminal/tabLifecycle'
import type { ActionMenuItem } from './ActionMenu'
import { MenuShortcut } from './MenuShortcut'

const closeLabel = (count: number): string => (count === 1 ? 'Fermer le workspace du groupe' : `Fermer les ${count} workspaces du groupe`)

export const groupItems = (session: Session | null, groupId: string): ActionMenuItem[] => {
  const workspaces = session?.workspaces ?? []
  const { first, last } = groupBounds(workspaces, groupId)
  const count = session ? groupMembers(session, groupId).length : 0
  return [
    { id: 'new-workspace-in-group', label: 'Nouveau workspace dans le groupe', run: () => newWorkspaceInGroup(groupId) },
    { id: 'rename-group', label: 'Renommer le groupe', detail: <MenuShortcut keys="F2" />, run: () => startRenameGroup(groupId) },
    { id: 'group-color', label: 'Couleur…', run: () => openGroupColor(groupId) },
    { id: 'group-notes', label: 'Notes du groupe', run: () => openGroupNotes(groupId) },
    { id: 'move-group-up', label: 'Monter', detail: <MenuShortcut keys="Alt+↑" />, disabled: first <= 0, run: () => moveGroup(groupId, -1) },
    { id: 'move-group-down', label: 'Descendre', detail: <MenuShortcut keys="Alt+↓" />, disabled: last < 0 || last >= workspaces.length - 1, run: () => moveGroup(groupId, 1) },
    { id: 'dissolve-group', label: 'Dissoudre le groupe', run: () => dissolveGroup(groupId) },
    { id: 'close-group', label: closeLabel(count), run: () => closeGroupKeepingText(groupId) },
  ]
}

export const workspaceGroupItems = (session: Session | null, workspaceId: string): ActionMenuItem[] => {
  if (!session) {
    return []
  }
  const current = findGroup(session, session.workspaces.find((workspace) => workspace.id === workspaceId)?.group)
  return [
    { id: 'new-group', label: 'Nouveau groupe avec ce workspace', run: () => createGroupWith(workspaceId) },
    ...session.groups
      .filter((group) => group !== current)
      .map((group) => ({ id: `join-group-${group.id}`, label: `Déplacer dans le groupe « ${group.name} »`, run: () => joinGroup(workspaceId, group.id) })),
    ...(current ? [{ id: 'leave-group', label: `Retirer du groupe « ${current.name} »`, run: () => leaveGroup(workspaceId) }] : []),
  ]
}
