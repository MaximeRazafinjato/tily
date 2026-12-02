import { bridge } from '../bridge/bridge'
import { AgentState, type PaneAgent } from '../bridge/messages'
import { panesOf, type QueuedTask, type Session } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { TaskSource, type TaskDraft } from '../store/taskStore'
import { launchTask } from './taskActions'

const DEFAULT_LIMIT = 3
const LAUNCH_GRACE_MS = 120_000
const MAX_QUEUED = 20
const BUSY = new Set([AgentState.Working, AgentState.Waiting])

const launching = new Map<string, { branch: string; at: number }>()
let pumping = false

export const agentLimit = (): number => useHostStore.getState().settingsSnapshot?.settings.maxAgents ?? DEFAULT_LIMIT

const busyTask = (session: Session, agents: Record<string, PaneAgent>, branch: string): boolean =>
  session.workspaces.some((workspace) => workspace.task?.branch === branch && workspace.tabs.some((tab) => panesOf(tab.tree).some((pane) => agents[pane.id])))

export const agentsAtWork = (session: Session | null, agents: Record<string, PaneAgent>): number => {
  if (!session) {
    return 0
  }
  const working = session.workspaces.filter(
    (workspace) => workspace.task && workspace.tabs.some((tab) => panesOf(tab.tree).some((pane) => BUSY.has(agents[pane.id]?.state as AgentState))),
  ).length
  const now = Date.now()
  const starting = [...launching.entries()].filter(([id, launch]) => {
    const pending = now - launch.at < LAUNCH_GRACE_MS && !busyTask(session, agents, launch.branch)
    if (!pending) {
      launching.delete(id)
    }
    return pending
  }).length
  return working + starting
}

export const agentSlotsFull = (): boolean => agentsAtWork(useSessionStore.getState().session, useAgentStore.getState().agents) >= agentLimit()

const draftOf = (queued: QueuedTask): TaskDraft => ({
  title: queued.title,
  brief: queued.brief,
  branch: queued.branch,
  branchEdited: true,
  repository: queued.repository,
  project: queued.project,
  base: queued.base,
  planFirst: queued.planFirst,
  install: queued.install,
  database: queued.database,
  source: queued.issue !== undefined ? TaskSource.Issue : TaskSource.Text,
  issue: queued.issue ?? null,
  template: null,
})

export const queueTaskDraft = (draft: TaskDraft): void => {
  const queued: QueuedTask = {
    id: crypto.randomUUID().replace(/-/g, ''),
    title: draft.title.trim(),
    brief: draft.brief.trim(),
    branch: draft.branch.trim(),
    repository: draft.repository,
    project: draft.project,
    base: draft.base,
    planFirst: draft.planFirst,
    install: draft.install,
    database: draft.database,
    ...(draft.issue ? { issue: draft.issue } : {}),
    queuedAtUtc: new Date().toISOString(),
  }
  useSessionStore.getState().change((session) => {
    session.taskQueue = [...(session.taskQueue ?? []), queued].slice(0, MAX_QUEUED)
  })
  useHostStore.getState().setStatus(`« ${queued.title} » attend dans la file de l’Atelier : elle démarrera dès qu’un agent finit son tour (${agentLimit()} au travail au plus).`)
  pumpTaskQueue()
}

export const removeQueuedTask = (id: string): void =>
  useSessionStore.getState().change((session) => {
    session.taskQueue = (session.taskQueue ?? []).filter((queued) => queued.id !== id)
  })

const startQueued = async (queued: QueuedTask, focus: boolean): Promise<void> => {
  removeQueuedTask(queued.id)
  launching.set(queued.id, { branch: queued.branch, at: Date.now() })
  try {
    const error = await launchTask(draftOf(queued), focus)
    if (error) {
      launching.delete(queued.id)
      useHostStore.getState().setStatus(`Tâche « ${queued.title} » de la file non démarrée : ${error}`, StatusLevel.Error)
    } else if (!focus) {
      useHostStore.getState().setStatus(`Tâche « ${queued.title} » démarrée depuis la file.`)
    }
  } catch (error) {
    launching.delete(queued.id)
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}

export const startQueuedTaskNow = (id: string): void => {
  const queued = useSessionStore.getState().session?.taskQueue?.find((candidate) => candidate.id === id)
  if (queued) {
    void startQueued(queued, true)
  }
}

export const pumpTaskQueue = (): void => {
  const next = useSessionStore.getState().session?.taskQueue?.[0]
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
