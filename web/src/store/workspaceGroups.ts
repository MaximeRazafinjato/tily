import { cleanName, NOTE_MAX_CHARS, type Session, type WorkspaceGroup } from '../model/session'
import { findGroup, groupBounds } from '../model/workspaceGroups'

const indexOfWorkspace = (draft: Session, workspaceId: string): number => draft.workspaces.findIndex((workspace) => workspace.id === workspaceId)

export const moveWorkspaceToIn = (draft: Session, workspaceId: string, beforeWorkspaceId: string | undefined, groupId: string | undefined): void => {
  const index = indexOfWorkspace(draft, workspaceId)
  if (index < 0) {
    return
  }
  const [workspace] = draft.workspaces.splice(index, 1)
  if (groupId) {
    workspace.group = groupId
  } else {
    delete workspace.group
  }
  const before = beforeWorkspaceId === workspaceId ? index : beforeWorkspaceId ? indexOfWorkspace(draft, beforeWorkspaceId) : -1
  draft.workspaces.splice(before < 0 ? draft.workspaces.length : before, 0, workspace)
}

export const moveWorkspaceIn = (draft: Session, workspaceId: string, offset: number): void => {
  const workspaces = draft.workspaces
  const index = indexOfWorkspace(draft, workspaceId)
  const workspace = workspaces[index]
  if (!workspace) {
    return
  }
  const neighbor = workspaces[index + offset]
  if (neighbor && neighbor.group === workspace.group) {
    workspaces.splice(index, 1)
    workspaces.splice(index + offset, 0, workspace)
  } else if (workspace.group) {
    delete workspace.group
  } else if (neighbor?.group) {
    const group = findGroup(draft, neighbor.group)
    if (group && !group.collapsed) {
      workspace.group = group.id
      return
    }
    const { first, last } = groupBounds(workspaces, neighbor.group)
    workspaces.splice(index, 1)
    workspaces.splice(offset < 0 ? first : last, 0, workspace)
  }
}

export const joinGroupIn = (draft: Session, workspaceId: string, groupId: string): void => {
  const { last } = groupBounds(draft.workspaces, groupId)
  if (last >= 0) {
    moveWorkspaceToIn(draft, workspaceId, draft.workspaces[last + 1]?.id, groupId)
  }
}

export const leaveGroupIn = (draft: Session, workspaceId: string): void => {
  const workspace = draft.workspaces.find((candidate) => candidate.id === workspaceId)
  if (workspace?.group) {
    const { last } = groupBounds(draft.workspaces, workspace.group)
    moveWorkspaceToIn(draft, workspaceId, draft.workspaces[last + 1]?.id, undefined)
  }
}

export const createGroupWithIn = (draft: Session, workspaceId: string, group: WorkspaceGroup): void => {
  const workspace = draft.workspaces.find((candidate) => candidate.id === workspaceId)
  if (workspace) {
    if (workspace.group) {
      leaveGroupIn(draft, workspaceId)
    }
    draft.groups.push(group)
    workspace.group = group.id
  }
}

export const moveGroupIn = (draft: Session, groupId: string, offset: number): void => {
  const workspaces = draft.workspaces
  const { first, last } = groupBounds(workspaces, groupId)
  const neighborIndex = offset < 0 ? first - 1 : last + 1
  const neighbor = workspaces[neighborIndex]
  if (first < 0 || !neighbor) {
    return
  }
  const span = neighbor.group ? groupBounds(workspaces, neighbor.group) : { first: neighborIndex, last: neighborIndex }
  const block = workspaces.splice(first, last - first + 1)
  workspaces.splice(offset < 0 ? span.first : span.last - block.length + 1, 0, ...block)
}

export const moveGroupBeforeIn = (draft: Session, groupId: string, beforeWorkspaceId: string | undefined): void => {
  const block = draft.workspaces.filter((workspace) => workspace.group === groupId)
  const rest = draft.workspaces.filter((workspace) => workspace.group !== groupId)
  const anchor = rest.find((workspace) => workspace.id === beforeWorkspaceId)
  if (block.length === 0 || (beforeWorkspaceId && !anchor)) {
    return
  }
  const anchorIndex = anchor ? rest.findIndex((workspace) => workspace === anchor || (anchor.group !== undefined && workspace.group === anchor.group)) : rest.length
  const reordered = [...rest.slice(0, anchorIndex), ...block, ...rest.slice(anchorIndex)]
  if (reordered.some((workspace, index) => workspace !== draft.workspaces[index])) {
    draft.workspaces = reordered
  }
}

export const dissolveGroupIn = (draft: Session, groupId: string): void => {
  for (const workspace of draft.workspaces) {
    if (workspace.group === groupId) {
      delete workspace.group
    }
  }
  draft.groups = draft.groups.filter((group) => group.id !== groupId)
}

export const renameGroupIn = (draft: Session, groupId: string, name: string): void => {
  const group = findGroup(draft, groupId)
  const cleaned = cleanName(name.trim()).trim()
  if (group && cleaned.length > 0) {
    group.name = cleaned
  }
}

export const setGroupColorIn = (draft: Session, groupId: string, color: string | undefined): void => {
  const group = findGroup(draft, groupId)
  if (group) {
    group.color = color
  }
}

export const setGroupNoteIn = (draft: Session, groupId: string, note: string): void => {
  const group = findGroup(draft, groupId)
  if (group) {
    group.note = note.slice(0, NOTE_MAX_CHARS) || undefined
  }
}

export const toggleGroupIn = (draft: Session, groupId: string): void => {
  const group = findGroup(draft, groupId)
  if (group) {
    group.collapsed = !group.collapsed
  }
}

export const setGroupsCollapsedIn = (draft: Session, collapsed: boolean): void => {
  for (const group of draft.groups) {
    if (group.collapsed !== collapsed) {
      group.collapsed = collapsed
    }
  }
}
