import type { Session, Workspace, WorkspaceGroup } from './session'

export interface WorkspaceBlock {
  group?: WorkspaceGroup
  workspaces: Workspace[]
}

export const findGroup = (session: Session, groupId: string | undefined): WorkspaceGroup | undefined =>
  groupId ? session.groups.find((group) => group.id === groupId) : undefined

export const groupMembers = (session: Session, groupId: string): Workspace[] => session.workspaces.filter((workspace) => workspace.group === groupId)

export const groupOfWorkspace = (session: Session, workspaceId: string): WorkspaceGroup | undefined =>
  findGroup(session, session.workspaces.find((workspace) => workspace.id === workspaceId)?.group)

export const workspaceBlocks = (session: Pick<Session, 'workspaces' | 'groups'>): WorkspaceBlock[] =>
  session.workspaces.filter((workspace) => !workspace.mission).reduce<WorkspaceBlock[]>((blocks, workspace) => {
    const last = blocks.at(-1)
    const group = workspace.group ? session.groups.find((candidate) => candidate.id === workspace.group) : undefined
    if (group && last?.group === group) {
      last.workspaces.push(workspace)
    } else {
      blocks.push({ group, workspaces: [workspace] })
    }
    return blocks
  }, [])

export const groupBounds = (workspaces: Workspace[], groupId: string): { first: number; last: number } => ({
  first: workspaces.findIndex((workspace) => workspace.group === groupId),
  last: workspaces.findLastIndex((workspace) => workspace.group === groupId),
})

export const nextGroupName = (session: Session): string => `Groupe ${session.groups.length + 1}`

const contiguousOrder = (workspaces: Workspace[]): Workspace[] => {
  const placed = new Set<string>()
  return workspaces.flatMap((workspace) => {
    if (!workspace.group) {
      return [workspace]
    }
    if (placed.has(workspace.group)) {
      return []
    }
    placed.add(workspace.group)
    return workspaces.filter((member) => member.group === workspace.group)
  })
}

export const settleGroups = (draft: Session, previousActive: string): void => {
  const known = new Set(draft.groups.map((group) => group.id))
  for (const workspace of draft.workspaces) {
    if (workspace.group !== undefined && !known.has(workspace.group)) {
      delete workspace.group
    }
  }
  const ordered = contiguousOrder(draft.workspaces)
  if (ordered.some((workspace, index) => workspace !== draft.workspaces[index])) {
    draft.workspaces = ordered
  }
  const used = new Set(draft.workspaces.flatMap((workspace) => workspace.group ?? []))
  if (draft.groups.some((group) => !used.has(group.id))) {
    draft.groups = draft.groups.filter((group) => used.has(group.id))
  }
  if (draft.active !== previousActive) {
    const group = groupOfWorkspace(draft, draft.active)
    if (group?.collapsed) {
      group.collapsed = false
    }
  }
}
