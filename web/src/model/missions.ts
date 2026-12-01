import { AgentState, type PaneAgent } from '../bridge/messages'
import { panesOf, SplitAxis, type Pane, type SplitNode, type Workspace } from './session'

const ORDER: AgentState[] = [AgentState.Waiting, AgentState.Error, AgentState.Working, AgentState.Unknown, AgentState.Done]
const CHIEF_SHARE = 0.4

export const missionPanes = (workspace: Workspace): Pane[] => workspace.tabs.flatMap((tab) => panesOf(tab.tree))

export const missionChief = (workspace: Workspace): Pane | undefined => missionPanes(workspace)[0]

export const missionState = (workspace: Workspace, agents: Record<string, PaneAgent>): AgentState | undefined => {
  const state = missionPanes(workspace)
    .map((pane) => agents[pane.id]?.state)
    .filter((candidate): candidate is AgentState => candidate !== undefined)
    .sort((a, b) => ORDER.indexOf(a) - ORDER.indexOf(b))[0]
  return workspace.mission?.doneAtUtc && (state === undefined || state === AgentState.Done || state === AgentState.Unknown) ? AgentState.Done : state
}

export const missionAgentCount = (workspace: Workspace): number => Math.max(0, missionPanes(workspace).length - 1)

export const missionContaining = (workspaces: Workspace[], paneId: string): Workspace | undefined =>
  workspaces.find((workspace) => workspace.mission && missionPanes(workspace).some((pane) => pane.id === paneId))

export const sameAgentName = (label: string | undefined, name: string): boolean =>
  (label ?? '').trim().localeCompare(name.trim(), 'fr', { sensitivity: 'base' }) === 0

const stack = (nodes: SplitNode[], axis: SplitAxis): SplitNode => {
  if (nodes.length === 1) {
    return nodes[0]
  }
  const half = Math.floor(nodes.length / 2)
  return { axis, ratio: half / nodes.length, a: stack(nodes.slice(0, half), axis), b: stack(nodes.slice(half), axis) }
}

const grid = (panes: Pane[]): SplitNode => {
  const columns = Math.ceil(Math.sqrt(panes.length))
  const rows: SplitNode[] = []
  for (let start = 0; start < panes.length; start += columns) {
    rows.push(stack(panes.slice(start, start + columns).map((pane) => ({ pane })), SplitAxis.Horizontal))
  }
  return stack(rows, SplitAxis.Vertical)
}

export const missionTree = (panes: Pane[]): SplitNode => {
  const [chief, ...agents] = panes
  return agents.length === 0 ? { pane: chief } : { axis: SplitAxis.Horizontal, ratio: CHIEF_SHARE, a: { pane: chief }, b: grid(agents) }
}
