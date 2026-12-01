import { AgentState, type PaneAgent } from '../bridge/messages'
import { panesOf, type Pane, type Workspace } from './session'

const ORDER: AgentState[] = [AgentState.Waiting, AgentState.Error, AgentState.Working, AgentState.Unknown, AgentState.Done]

export const missionPanes = (workspace: Workspace): Pane[] => workspace.tabs.flatMap((tab) => panesOf(tab.tree))

export const missionChief = (workspace: Workspace): Pane | undefined => missionPanes(workspace)[0]

export const missionState = (workspace: Workspace, agents: Record<string, PaneAgent>): AgentState | undefined =>
  missionPanes(workspace)
    .map((pane) => agents[pane.id]?.state)
    .filter((state): state is AgentState => state !== undefined)
    .sort((a, b) => ORDER.indexOf(a) - ORDER.indexOf(b))[0]

export const missionAgentCount = (workspace: Workspace): number => Math.max(0, missionPanes(workspace).length - 1)
