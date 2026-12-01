import { AgentState, type PaneAgent } from '../bridge/messages'
import { panesOf, type Session, type Workspace } from './session'

const CLAUDE_AGENT = 'claude'
const PREPARATION_MS = 3 * 60 * 1000
const SLUG_LENGTH = 40
const BRANCH_PREFIX = 'feat/'

export enum TaskStatus {
  Preparing = 'preparing',
  Working = 'working',
  Waiting = 'waiting',
  ToReview = 'toReview',
  Failed = 'failed',
  Idle = 'idle',
}

export enum TaskGroup {
  ForYou = 'forYou',
  AtWork = 'atWork',
  Paused = 'paused',
}

export interface TaskEntry {
  workspace: Workspace
  status: TaskStatus
  agentPane?: string
  agent?: PaneAgent
}

export const TASK_GROUPS: { group: TaskGroup; title: string; empty: string }[] = [
  { group: TaskGroup.ForYou, title: 'Vous attendent', empty: 'Rien ne vous attend.' },
  { group: TaskGroup.AtWork, title: 'Au travail', empty: 'Aucun agent au travail.' },
  { group: TaskGroup.Paused, title: 'Sans agent', empty: '' },
]

const GROUP_OF: Record<TaskStatus, TaskGroup> = {
  [TaskStatus.Waiting]: TaskGroup.ForYou,
  [TaskStatus.ToReview]: TaskGroup.ForYou,
  [TaskStatus.Failed]: TaskGroup.ForYou,
  [TaskStatus.Working]: TaskGroup.AtWork,
  [TaskStatus.Preparing]: TaskGroup.AtWork,
  [TaskStatus.Idle]: TaskGroup.Paused,
}

const STATUS_OF_AGENT: Record<AgentState, TaskStatus> = {
  [AgentState.Waiting]: TaskStatus.Waiting,
  [AgentState.Working]: TaskStatus.Working,
  [AgentState.Done]: TaskStatus.ToReview,
  [AgentState.Error]: TaskStatus.Failed,
  [AgentState.Unknown]: TaskStatus.Working,
}

const AGENT_PRIORITY: AgentState[] = [AgentState.Waiting, AgentState.Error, AgentState.Working, AgentState.Done, AgentState.Unknown]

export const TASK_STATUS_LABELS: Record<TaskStatus, string> = {
  [TaskStatus.Preparing]: 'Préparation',
  [TaskStatus.Working]: 'En cours',
  [TaskStatus.Waiting]: 'En attente',
  [TaskStatus.ToReview]: 'À relire',
  [TaskStatus.Failed]: 'En erreur',
  [TaskStatus.Idle]: 'Sans agent',
}

export const TASK_STATUS_ICONS: Record<TaskStatus, AgentState> = {
  [TaskStatus.Preparing]: AgentState.Unknown,
  [TaskStatus.Working]: AgentState.Working,
  [TaskStatus.Waiting]: AgentState.Waiting,
  [TaskStatus.ToReview]: AgentState.Done,
  [TaskStatus.Failed]: AgentState.Error,
  [TaskStatus.Idle]: AgentState.Unknown,
}

export const taskGroup = (status: TaskStatus): TaskGroup => GROUP_OF[status]

const claudeOf = (workspace: Workspace, agents: Record<string, PaneAgent>): PaneAgent | undefined =>
  workspace.tabs
    .flatMap((tab) => panesOf(tab.tree))
    .map((pane) => agents[pane.id])
    .filter((agent): agent is PaneAgent => agent?.agent === CLAUDE_AGENT)
    .sort((a, b) => AGENT_PRIORITY.indexOf(a.state) - AGENT_PRIORITY.indexOf(b.state))[0]

export const taskEntry = (workspace: Workspace, agents: Record<string, PaneAgent>, now: number): TaskEntry => {
  const agent = claudeOf(workspace, agents)
  if (agent) {
    return { workspace, status: STATUS_OF_AGENT[agent.state], agentPane: agent.paneId, agent }
  }
  const age = now - Date.parse(workspace.task?.createdAtUtc ?? '')
  return { workspace, status: age >= 0 && age < PREPARATION_MS ? TaskStatus.Preparing : TaskStatus.Idle }
}

export const taskEntries = (session: Session, agents: Record<string, PaneAgent>, now: number): TaskEntry[] =>
  session.workspaces.filter((workspace) => workspace.task).map((workspace) => taskEntry(workspace, agents, now))

export const branchOfTitle = (title: string): string => {
  const slug = title
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, SLUG_LENGTH)
    .replace(/-+$/g, '')
  return slug.length > 0 ? `${BRANCH_PREFIX}${slug}` : ''
}

export const taskPrompt = (title: string, brief: string): string => `Tâche : ${title.trim()}\n\n${brief.trim()}`
