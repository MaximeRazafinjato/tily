import type { Session } from '../model/session'
import { sortedTabs, sortedWorkspaces } from '../model/workspaceTree'

const sameOrder = <T>(left: T[], right: T[]): boolean => left.every((item, index) => item === right[index])

export const sortWorkspaceTreeIn = (draft: Session): void => {
  const workspaces = sortedWorkspaces(draft)
  if (!sameOrder(workspaces, draft.workspaces)) {
    draft.workspaces = workspaces
  }
  for (const workspace of draft.workspaces) {
    const tabs = sortedTabs(workspace.tabs)
    if (!sameOrder(tabs, workspace.tabs)) {
      workspace.tabs = tabs
    }
  }
}

export const setWorkspaceTreeFoldedIn = (draft: Session, folded: boolean): void => {
  for (const group of draft.groups) {
    if (group.collapsed !== folded) {
      group.collapsed = folded
    }
  }
  for (const workspace of draft.workspaces) {
    if (workspace.expanded !== !folded) {
      workspace.expanded = !folded
    }
  }
}
