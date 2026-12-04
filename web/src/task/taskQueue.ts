import { bridge } from '../bridge/bridge'
import { AgentState, type PaneAgent } from '../bridge/messages'
import { MissionAutonomy, panesOf, type QueuedTask, type Session } from '../model/session'
import { clampText, TASK_BRIEF_MAX, TASK_TITLE_MAX } from '../model/tasks'
import { useAgentStore } from '../store/agentStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { TaskSource, type TaskDraft } from '../store/taskStore'
import { launchTask } from './taskActions'

const DEFAULT_LIMIT = 3
const LAUNCH_GRACE_MS = 10 * 60 * 1000
const MAX_QUEUED = 20
const MAX_ERROR_CHARS = 500
const BUSY = new Set([AgentState.Working, AgentState.Waiting])
const QUEUE_FULL = `La file est pleine (${MAX_QUEUED} tâches) : démarrez ou retirez une tâche de la file avant d’en ajouter une.`

const launching = new Map<string, { branch: string; at: number }>()
let pumping = false

export const agentLimit = (): number => useHostStore.getState().settingsSnapshot?.settings.maxAgents ?? DEFAULT_LIMIT

const busy = (agents: Record<string, PaneAgent>, paneIds: string[]): boolean => paneIds.some((paneId) => BUSY.has(agents[paneId]?.state as AgentState))

const taskPanes = (session: Session, branch?: string): string[][] =>
  session.workspaces
    .filter((workspace) => workspace.task && (branch === undefined || workspace.task.branch === branch))
    .map((workspace) => workspace.tabs.flatMap((tab) => panesOf(tab.tree).map((pane) => pane.id)))

export const agentsAtWork = (session: Session | null, agents: Record<string, PaneAgent>): number => {
  if (!session) {
    return 0
  }
  const working = taskPanes(session).filter((paneIds) => busy(agents, paneIds)).length
  const now = Date.now()
  for (const [id, launch] of launching) {
    if (now - launch.at >= LAUNCH_GRACE_MS || taskPanes(session, launch.branch).some((paneIds) => busy(agents, paneIds))) {
      launching.delete(id)
    }
  }
  return working + launching.size
}

export const agentSlotsFull = (): boolean => agentsAtWork(useSessionStore.getState().session, useAgentStore.getState().agents) >= agentLimit()

export const noteTaskLaunch = (branch: string): string => {
  const id = crypto.randomUUID()
  launching.set(id, { branch, at: Date.now() })
  return id
}

export const forgetTaskLaunch = (id: string): void => {
  launching.delete(id)
}

const draftOf = (queued: QueuedTask): TaskDraft => ({
  title: queued.title,
  brief: queued.brief,
  branch: queued.branch,
  branchEdited: true,
  repository: queued.repository,
  project: queued.project,
  base: queued.base,
  planFirst: queued.planFirst,
  autonomy: queued.autonomy ?? MissionAutonomy.Ask,
  install: queued.install,
  database: queued.database,
  source: queued.issue !== undefined ? TaskSource.Issue : TaskSource.Text,
  issue: queued.issue ?? null,
  template: null,
  ...(queued.group ? { group: queued.group } : {}),
})

const changeQueue = (change: (queue: QueuedTask[]) => QueuedTask[]): void =>
  useSessionStore.getState().change((session) => {
    session.taskQueue = change(session.taskQueue ?? [])
  })

export const taskQueueFull = (): boolean => (useSessionStore.getState().session?.taskQueue ?? []).length >= MAX_QUEUED

export const queueTaskDraft = (draft: TaskDraft): boolean => {
  if (taskQueueFull()) {
    useHostStore.getState().setStatus(QUEUE_FULL, StatusLevel.Error)
    return false
  }
  const queued: QueuedTask = {
    id: crypto.randomUUID().replace(/-/g, ''),
    title: clampText(draft.title.trim(), TASK_TITLE_MAX),
    brief: clampText(draft.brief.trim(), TASK_BRIEF_MAX),
    branch: draft.branch.trim(),
    repository: draft.repository,
    project: draft.project,
    base: draft.base,
    planFirst: draft.planFirst,
    autonomy: draft.autonomy,
    install: draft.install,
    database: draft.database,
    ...(draft.issue ? { issue: draft.issue } : {}),
    ...(draft.group ? { group: draft.group } : {}),
    queuedAtUtc: new Date().toISOString(),
  }
  changeQueue((queue) => [...queue, queued])
  useHostStore.getState().setStatus(`« ${queued.title} » attend dans la file de l’Atelier : elle démarrera dès qu’un agent finit son tour (${agentLimit()} au travail au plus).`)
  pumpTaskQueue()
  return true
}

export const removeQueuedTask = (id: string): void => changeQueue((queue) => queue.filter((queued) => queued.id !== id))

const putBack = (queued: QueuedTask, index: number, error: string): void => {
  changeQueue((queue) => [...queue.slice(0, index), { ...queued, error: clampText(error, MAX_ERROR_CHARS) }, ...queue.slice(index)].slice(0, MAX_QUEUED))
  useHostStore.getState().setStatus(`Tâche « ${queued.title} » non démarrée, gardée dans la file : ${error}`, StatusLevel.Error)
}

const startQueued = async (queued: QueuedTask, focus: boolean): Promise<void> => {
  const index = Math.max(0, (useSessionStore.getState().session?.taskQueue ?? []).findIndex((candidate) => candidate.id === queued.id))
  const ready: QueuedTask = { ...queued, error: undefined }
  removeQueuedTask(queued.id)
  const launch = noteTaskLaunch(queued.branch)
  const failed = (error: string) => {
    forgetTaskLaunch(launch)
    putBack(ready, index, error)
  }
  try {
    const error = await launchTask(draftOf(ready), focus, failed)
    if (error) {
      failed(error)
    } else if (!focus) {
      useHostStore.getState().setStatus(`Tâche « ${queued.title} » démarrée depuis la file.`)
    }
  } catch (error) {
    failed((error as Error).message)
  }
}

export const startQueuedTaskNow = (id: string): void => {
  const queued = useSessionStore.getState().session?.taskQueue?.find((candidate) => candidate.id === id)
  if (queued) {
    void startQueued(queued, true)
  }
}

export const pumpTaskQueue = (): void => {
  const next = useSessionStore.getState().session?.taskQueue?.find((queued) => !queued.error)
  if (pumping || !next || agentSlotsFull()) {
    return
  }
  pumping = true
  void startQueued(next, false).finally(() => {
    pumping = false
  })
}

export const trackTaskQueue = (): (() => void) => {
  bridge.send({ type: 'settings.get' })
  const stopAgents = useAgentStore.subscribe((state, previous) => {
    if (state.agents !== previous.agents) {
      pumpTaskQueue()
    }
  })
  const timer = window.setInterval(pumpTaskQueue, 30_000)
  return () => {
    stopAgents()
    window.clearInterval(timer)
  }
}
