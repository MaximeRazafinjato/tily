import { MergeRequestState, type BranchMergeRequests, type MergeRequest } from '../bridge/forgeMessages'
import { AgentState, type PaneAgent } from '../bridge/messages'
import { panesOf, type Session, type Workspace } from './session'

const CLAUDE_AGENT = 'claude'
const PREPARATION_MS = 3 * 60 * 1000
const SLUG_LENGTH = 40
const BRANCH_PREFIX = 'feat/'
export const TASK_TITLE_MAX = 200
export const REVIEWER_LABEL = 'Relecteur'
export const TASK_BRIEF_MAX = 20_000
export const CAPTURE_SOURCE_MAX = 200

export const clampText = (text: string, max: number): string => (text.length > max ? `${text.slice(0, max - 1)}…` : text)

export enum TaskStatus {
  Preparing = 'preparing',
  Working = 'working',
  Waiting = 'waiting',
  ToReview = 'toReview',
  Failed = 'failed',
  InMergeRequest = 'inMergeRequest',
  Merged = 'merged',
  Idle = 'idle',
}

export enum TaskGroup {
  ForYou = 'forYou',
  AtWork = 'atWork',
  InMergeRequest = 'inMergeRequest',
  ToClean = 'toClean',
  Paused = 'paused',
}

export interface TaskEntry {
  workspace: Workspace
  status: TaskStatus
  agentPane?: string
  agent?: PaneAgent
  mergeRequest?: MergeRequest
}

export const TASK_GROUPS: { group: TaskGroup; title: string; empty: string }[] = [
  { group: TaskGroup.ForYou, title: 'Vous attendent', empty: 'Rien ne vous attend.' },
  { group: TaskGroup.AtWork, title: 'Au travail', empty: 'Aucun agent au travail.' },
  { group: TaskGroup.InMergeRequest, title: 'En MR', empty: '' },
  { group: TaskGroup.ToClean, title: 'À nettoyer', empty: '' },
  { group: TaskGroup.Paused, title: 'Sans agent', empty: '' },
]

const GROUP_OF: Record<TaskStatus, TaskGroup> = {
  [TaskStatus.Waiting]: TaskGroup.ForYou,
  [TaskStatus.ToReview]: TaskGroup.ForYou,
  [TaskStatus.Failed]: TaskGroup.ForYou,
  [TaskStatus.Working]: TaskGroup.AtWork,
  [TaskStatus.Preparing]: TaskGroup.AtWork,
  [TaskStatus.InMergeRequest]: TaskGroup.InMergeRequest,
  [TaskStatus.Merged]: TaskGroup.ToClean,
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
  [TaskStatus.InMergeRequest]: 'En MR',
  [TaskStatus.Merged]: 'Fusionnée',
  [TaskStatus.Idle]: 'Sans agent',
}

export const TASK_STATUS_ICONS: Record<TaskStatus, AgentState> = {
  [TaskStatus.Preparing]: AgentState.Unknown,
  [TaskStatus.Working]: AgentState.Working,
  [TaskStatus.Waiting]: AgentState.Waiting,
  [TaskStatus.ToReview]: AgentState.Done,
  [TaskStatus.Failed]: AgentState.Error,
  [TaskStatus.InMergeRequest]: AgentState.Done,
  [TaskStatus.Merged]: AgentState.Done,
  [TaskStatus.Idle]: AgentState.Unknown,
}

export const taskGroup = (status: TaskStatus): TaskGroup => GROUP_OF[status]

const claudeOf = (workspace: Workspace, agents: Record<string, PaneAgent>): PaneAgent | undefined =>
  workspace.tabs
    .flatMap((tab) => panesOf(tab.tree))
    .filter((pane) => pane.label !== REVIEWER_LABEL)
    .map((pane) => agents[pane.id])
    .filter((agent): agent is PaneAgent => agent?.agent === CLAUDE_AGENT)
    .sort((a, b) => AGENT_PRIORITY.indexOf(a.state) - AGENT_PRIORITY.indexOf(b.state))[0]

export const mergeRequestOf = (forge: BranchMergeRequests | undefined): MergeRequest | undefined =>
  forge?.items.find((item) => item.state === MergeRequestState.Open) ?? forge?.items.find((item) => item.state === MergeRequestState.Merged)

const BUSY = new Set([TaskStatus.Waiting, TaskStatus.Failed, TaskStatus.Working])

export const taskEntry = (workspace: Workspace, agents: Record<string, PaneAgent>, now: number, forge?: BranchMergeRequests): TaskEntry => {
  const agent = claudeOf(workspace, agents)
  const mergeRequest = mergeRequestOf(forge)
  const age = now - Date.parse(workspace.task?.createdAtUtc ?? '')
  const fromAgent = agent ? STATUS_OF_AGENT[agent.state] : age >= 0 && age < PREPARATION_MS ? TaskStatus.Preparing : TaskStatus.Idle
  const status =
    mergeRequest?.state === MergeRequestState.Merged && fromAgent !== TaskStatus.Waiting
      ? TaskStatus.Merged
      : mergeRequest?.state === MergeRequestState.Open && !BUSY.has(fromAgent)
        ? TaskStatus.InMergeRequest
        : fromAgent
  return { workspace, status, agentPane: agent?.paneId, agent, mergeRequest }
}

export const taskForgeKey = (workspace: Workspace): { path: string; branch: string } | undefined =>
  workspace.task?.worktree ? { path: workspace.task.worktree, branch: workspace.task.branch } : undefined

export const taskEntries = (session: Session, agents: Record<string, PaneAgent>, now: number, forgeOf: (workspace: Workspace) => BranchMergeRequests | undefined): TaskEntry[] =>
  session.workspaces.filter((workspace) => workspace.task).map((workspace) => taskEntry(workspace, agents, now, forgeOf(workspace)))

const slugOf = (title: string): string =>
  title
    .normalize('NFD')
    .replace(/\p{Diacritic}/gu, '')
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '')
    .slice(0, SLUG_LENGTH)
    .replace(/-+$/g, '')

export const branchOfTitle = (title: string): string => {
  const slug = slugOf(title)
  return slug.length > 0 ? `${BRANCH_PREFIX}${slug}` : ''
}

export const branchOfPattern = (pattern: string, title: string, issue: number | null): string => {
  const slug = slugOf(title)
  if (slug.length === 0) {
    return ''
  }
  const withIssue = issue ? pattern.replaceAll('{issue}', String(issue)) : pattern.replace(/[-_/]?\{issue\}[-_]?/g, (match) => (match.startsWith('/') ? '/' : ''))
  return withIssue.replaceAll('{titre}', slug).replace(/\/{2,}/g, '/').replace(/^[-_/]+/, '')
}

export const taskBranch = (pattern: string | null | undefined, title: string, issue: number | null): string =>
  pattern ? branchOfPattern(pattern, title, issue) : issue ? branchOfIssue(issue, title) : branchOfTitle(title)

export const branchOfIssue = (number: number, title: string): string => {
  const slug = slugOf(title)
  return `${BRANCH_PREFIX}${number}${slug.length > 0 ? `-${slug}` : ''}`
}

export interface DeliveredTurn {
  number: number
  summary?: string
  undone: boolean
  endedAtUtc?: string
  files: { path: string }[]
}

const MAX_TURN_FILES = 4

const turnLine = (turn: DeliveredTurn): string => {
  const files = turn.files.map((file) => file.path)
  const shown = files.length > MAX_TURN_FILES ? [...files.slice(0, MAX_TURN_FILES), `et ${files.length - MAX_TURN_FILES} autres`] : files
  const summary = turn.summary?.trim().split(/\r?\n/)[0] || 'sans résumé'
  return `- Tour ${turn.number} : ${summary}${shown.length > 0 ? ` (${shown.join(', ')})` : ''}`
}

export const taskMergeRequestDescription = (brief: string, turns: DeliveredTurn[], issue?: number): string => {
  const kept = turns.filter((turn) => turn.endedAtUtc && !turn.undone && turn.files.length > 0)
  return [brief.trim(), kept.length > 0 ? ['## Fait avec Claude', ...kept.map(turnLine)].join('\n') : '', issue ? `Closes #${issue}` : ''].filter(Boolean).join('\n\n')
}

const STEPS_HINT = 'Une fois ton plan validé, coche chaque étape dès qu’elle est terminée avec l’outil tily_task_step (numéro de l’étape dans ton plan).'

export const taskPrompt = (title: string, brief: string, planFirst = false): string =>
  [`Tâche : ${title.trim()}`, brief.trim(), ...(planFirst ? [STEPS_HINT] : [])].join('\n\n')
