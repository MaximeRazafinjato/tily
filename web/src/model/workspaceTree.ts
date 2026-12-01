import type { Session, Workspace } from './session'

const nameCollator = new Intl.Collator('fr', { numeric: true, sensitivity: 'base' })

const byName = <T extends { name: string }>(items: T[]): T[] => items.toSorted((left, right) => nameCollator.compare(left.name, right.name))

export const workspaceExpanded = (session: Pick<Session, 'active'>, workspace: Workspace): boolean => workspace.expanded ?? workspace.id === session.active

export const sortedWorkspaces = (session: Pick<Session, 'workspaces' | 'groups'>): Workspace[] => [
  ...byName(session.groups).flatMap((group) => byName(session.workspaces.filter((workspace) => workspace.group === group.id))),
  ...byName(session.workspaces.filter((workspace) => workspace.group === undefined)),
]

export const sortedTabs = <T extends { name: string }>(tabs: T[]): T[] => byName(tabs)

export const workspaceTreeUnfolded = (session: Session): boolean => {
  const collapsedGroups = new Set(session.groups.filter((group) => group.collapsed).map((group) => group.id))
  return (
    session.groups.some((group) => !group.collapsed) ||
    session.workspaces.some((workspace) => !(workspace.group && collapsedGroups.has(workspace.group)) && workspaceExpanded(session, workspace))
  )
}
