import type { Workspace, WorkspaceGroup } from '../model/session'
import type { WorkspaceBlock } from '../model/workspaceGroups'

export interface StripEntry {
  id: string
  workspace?: Workspace
  group?: WorkspaceGroup
  label?: WorkspaceGroup
  separated?: boolean
  members: Workspace[]
}

const GROUP_ENTRY_PREFIX = 'group:'

export const stripEntries = (blocks: WorkspaceBlock[]): StripEntry[] =>
  blocks.flatMap(({ group, workspaces }, blockIndex): StripEntry[] => {
    if (!group) {
      const afterGroup = blocks[blockIndex - 1]?.group !== undefined
      return workspaces.map((workspace, index) => ({ id: workspace.id, workspace, separated: afterGroup && index === 0, members: [workspace] }))
    }
    if (group.collapsed) {
      return [{ id: `${GROUP_ENTRY_PREFIX}${group.id}`, group, members: workspaces }]
    }
    return workspaces.map((workspace, index) => ({ id: workspace.id, workspace, label: index === 0 ? group : undefined, members: [workspace] }))
  })

export interface HeaderWorkspaceActions {
  select: (workspaceId: string) => void
  joinPane: (paneId: string) => void
  startRename: (workspaceId: string) => void
  commitRename: (name: string) => void
  cancelRename: () => void
}

const STRIP_GAP_PX = 4

const spanOf = (widths: number[]): number => widths.reduce((total, width) => total + width, 0) + STRIP_GAP_PX * Math.max(widths.length - 1, 0)

const leadingIndexes = (count: number, pinnedIndex: number): number[] => {
  const leading = Array.from({ length: count }, (_, index) => index)
  return pinnedIndex < count ? leading : [...leading.slice(0, count - 1), pinnedIndex]
}

export const visibleIndexes = (widths: number[], pinnedIndex: number, space: number, overflowWidth: number): number[] => {
  if (spanOf(widths) <= space) {
    return widths.map((_, index) => index)
  }
  for (let count = widths.length - 1; count > 1; count -= 1) {
    const indexes = leadingIndexes(count, pinnedIndex)
    if (spanOf(indexes.map((index) => widths[index])) + STRIP_GAP_PX + overflowWidth <= space) {
      return indexes
    }
  }
  return [pinnedIndex]
}
