import type { PointerEvent as ReactPointerEvent } from 'react'
import type { Session } from '../model/session'
import { findGroup, groupBounds } from '../model/workspaceGroups'
import type { DropLine } from '../bridge/windowMessages'
import { useUiStore, type WorkspaceDropTarget } from '../store/uiStore'
import { useSessionStore } from '../store/sessionStore'
import { trackOutsideDrag } from '../window/windowDrag'
import { detachWorkspace } from '../window/windowTransfer'
import { trackPointerDrag } from './pointerDrag'

const LIST_SELECTOR = '[data-workspace-list]'
const ROW_SELECTOR = '[data-drop-row]'
const GROUP_ROW_PREFIX = 'group:'
const HALF = 2
const END_OF_LIST: WorkspaceDropTarget = {}

export type MoveWorkspaceHandler = (workspaceId: string, beforeWorkspaceId?: string, groupId?: string) => void

export const groupRowId = (groupId: string): string => `${GROUP_ROW_PREFIX}${groupId}`

const nextWorkspaceId = (session: Session, index: number): string | undefined => session.workspaces[index + 1]?.id

const lastRowOfGroup = (session: Session, groupId: string, last: number): string => (findGroup(session, groupId)?.collapsed ? groupRowId(groupId) : session.workspaces[last].id)

const groupTarget = (session: Session, groupId: string, upper: boolean, forGroup: boolean): WorkspaceDropTarget => {
  const { first, last } = groupBounds(session.workspaces, groupId)
  const firstId = session.workspaces[first]?.id
  if (upper) {
    return { beforeWorkspaceId: firstId, line: { rowId: groupRowId(groupId), after: false } }
  }
  if (forGroup || findGroup(session, groupId)?.collapsed) {
    return { beforeWorkspaceId: nextWorkspaceId(session, last), groupId: forGroup ? undefined : groupId, line: { rowId: lastRowOfGroup(session, groupId, last), after: true } }
  }
  return { beforeWorkspaceId: firstId, groupId, line: { rowId: firstId, after: false } }
}

const workspaceTarget = (session: Session, workspaceId: string, upper: boolean, forGroup: boolean): WorkspaceDropTarget => {
  const index = session.workspaces.findIndex((workspace) => workspace.id === workspaceId)
  const groupId = session.workspaces[index]?.group
  if (forGroup && groupId) {
    return groupTarget(session, groupId, false, true)
  }
  const line: DropLine = { rowId: workspaceId, after: !upper }
  return { beforeWorkspaceId: upper ? workspaceId : nextWorkspaceId(session, index), groupId: forGroup ? undefined : groupId, line }
}

export const workspaceDropTargetAt = (x: number, y: number, forGroup = false): WorkspaceDropTarget | null => {
  const list = document.elementFromPoint(x, y)?.closest<HTMLElement>(LIST_SELECTOR)
  const session = useSessionStore.getState().session
  if (!list || !session) {
    return null
  }
  for (const row of list.querySelectorAll<HTMLElement>(ROW_SELECTOR)) {
    const { top, bottom, height } = row.getBoundingClientRect()
    if (y >= bottom) {
      continue
    }
    const upper = y < top + height / HALF
    const rowId = row.dataset.dropRow ?? ''
    return rowId.startsWith(GROUP_ROW_PREFIX) ? groupTarget(session, rowId.slice(GROUP_ROW_PREFIX.length), upper, forGroup) : workspaceTarget(session, rowId, upper, forGroup)
  }
  return END_OF_LIST
}

const sameDropTarget = (left: WorkspaceDropTarget | null, right: WorkspaceDropTarget | null): boolean =>
  left === right ||
  (left !== null &&
    right !== null &&
    left.beforeWorkspaceId === right.beforeWorkspaceId &&
    left.groupId === right.groupId &&
    left.line?.rowId === right.line?.rowId &&
    left.line?.after === right.line?.after)

export const dropLineAt = (target: WorkspaceDropTarget | null, rowId: string, after: boolean): boolean => target?.line !== undefined && target.line.rowId === rowId && target.line.after === after

export const dropsAtEnd = (target: WorkspaceDropTarget | null): boolean => target !== null && target.line === undefined

const followTarget = (x: number, y: number, forGroup: boolean): void => {
  const target = workspaceDropTargetAt(x, y, forGroup)
  const { workspaceDropTarget, setWorkspaceDropTarget } = useUiStore.getState()
  if (!sameDropTarget(workspaceDropTarget, target)) {
    setWorkspaceDropTarget(target)
  }
}

export const beginWorkspaceDrag = (event: ReactPointerEvent<HTMLElement>, workspaceId: string, onMove: MoveWorkspaceHandler): void => {
  let outside = false
  const workspace = useSessionStore.getState().session?.workspaces.find((candidate) => candidate.id === workspaceId)
  const outsideDrag = trackOutsideDrag(`Workspace « ${workspace?.name ?? ''} »`, workspace?.tabs.length === 1)
  trackPointerDrag(
    event,
    {
      start: () => useUiStore.getState().startDraggingWorkspace(workspaceId),
      move: (x, y) => {
        outside = outsideDrag.move(x, y)
        followTarget(x, y, false)
      },
      end: (dropped) => {
        outsideDrag.end()
        const { workspaceDropTarget, stopDraggingWorkspace } = useUiStore.getState()
        stopDraggingWorkspace()
        if (dropped && workspaceDropTarget) {
          onMove(workspaceId, workspaceDropTarget.beforeWorkspaceId, workspaceDropTarget.groupId)
        } else if (dropped && outside) {
          detachWorkspace(workspaceId, true)
        }
      },
    },
    { swallowClick: true },
  )
}

export const beginGroupDrag = (event: ReactPointerEvent<HTMLElement>, groupId: string, onMove: (groupId: string, beforeWorkspaceId?: string) => void): void =>
  trackPointerDrag(
    event,
    {
      start: () => useUiStore.getState().startDraggingGroup(groupId),
      move: (x, y) => followTarget(x, y, true),
      end: (dropped) => {
        const { workspaceDropTarget, stopDraggingGroup } = useUiStore.getState()
        stopDraggingGroup()
        if (dropped && workspaceDropTarget) {
          onMove(groupId, workspaceDropTarget.beforeWorkspaceId)
        }
      },
    },
    { swallowClick: true },
  )
