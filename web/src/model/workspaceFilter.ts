import type { GitContext } from '../bridge/messages'
import { filterSearchItems, type SearchItem } from '../palette/searchFilter'
import { panesOf, type Session, type Tab } from './session'
import { workspaceBlocks } from './workspaceGroups'

export interface WorkspaceFilter {
  matched: Set<string>
  context: Set<string>
  shownWorkspaces: Set<string>
  shownTabs: Set<string>
}

export interface FilterTarget {
  workspaceId: string
  tabId?: string
}

const TEXT_SEPARATOR = '\n'

const tabSearchText = (tab: Tab, contexts: Record<string, GitContext>): string =>
  panesOf(tab.tree)
    .flatMap((pane) => [pane.path, contexts[pane.id]?.branch ?? ''])
    .join(TEXT_SEPARATOR)

const searchItemsOf = (session: Session, contexts: Record<string, GitContext>): SearchItem[] => [
  ...session.groups.map((group) => ({ id: group.id, label: group.name, searchText: group.note ?? '' })),
  ...session.workspaces.flatMap((workspace) => [
    { id: workspace.id, label: workspace.name, searchText: workspace.note ?? '' },
    ...workspace.tabs.map((tab) => ({ id: tab.id, label: tab.name, searchText: tabSearchText(tab, contexts) })),
  ]),
]

export const isFilterActive = (text: string | null): text is string => text !== null && text.trim().length > 0

export const filterWorkspaceTree = (session: Session, text: string, contexts: Record<string, GitContext>): WorkspaceFilter => {
  const matched = new Set(filterSearchItems(searchItemsOf(session, contexts), text).map((item) => item.id))
  const filter: WorkspaceFilter = { matched, context: new Set(), shownWorkspaces: new Set(), shownTabs: new Set() }
  for (const workspace of session.workspaces) {
    const parentMatched = matched.has(workspace.id) || (workspace.group !== undefined && matched.has(workspace.group))
    const shownTabs = parentMatched ? workspace.tabs : workspace.tabs.filter((tab) => matched.has(tab.id))
    if (shownTabs.length === 0 && !parentMatched) {
      continue
    }
    filter.shownWorkspaces.add(workspace.id)
    shownTabs.forEach((tab) => filter.shownTabs.add(tab.id))
    if (!parentMatched) {
      filter.context.add(workspace.id)
    }
    if (workspace.group && !matched.has(workspace.group)) {
      filter.context.add(workspace.group)
    }
  }
  return filter
}

export const firstFilterTarget = (session: Session, filter: WorkspaceFilter): FilterTarget | null => {
  for (const { group, workspaces } of workspaceBlocks(session)) {
    if (group && filter.matched.has(group.id) && workspaces[0]) {
      return { workspaceId: workspaces[0].id }
    }
    for (const workspace of workspaces) {
      if (filter.matched.has(workspace.id)) {
        return { workspaceId: workspace.id }
      }
      const tab = workspace.tabs.find((candidate) => filter.matched.has(candidate.id))
      if (tab) {
        return { workspaceId: workspace.id, tabId: tab.id }
      }
    }
  }
  return null
}
