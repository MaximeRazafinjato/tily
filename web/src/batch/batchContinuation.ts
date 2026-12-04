import { batchStates, readyTasksOf } from '../model/batches'
import { panesOf, type Batch, type Session, type Workspace } from '../model/session'
import type { TaskEntry } from '../model/tasks'
import { requestOla } from '../companions/siteOla'
import { taskBranchKey, useForgeStore } from '../store/forgeStore'
import { taskEntries, taskForgeKey } from '../model/tasks'
import { useAgentStore } from '../store/agentStore'
import { useSessionStore } from '../store/sessionStore'
import { taskQueueFull } from '../task/taskQueue'
import { startReadyBatchTasks } from './batchActions'

const CHECK_MS = 30_000

let mergedSeen: Set<string> | null = null

const batchAgentPanes = (session: Session, batch: Batch): string[] => {
  const branches = new Set(batch.tasks.flatMap((task) => (task.branch ? [task.branch] : [])))
  const { agents } = useAgentStore.getState()
  return session.workspaces
    .filter((workspace) => workspace.task?.repository === batch.repository && branches.has(workspace.task.branch))
    .flatMap((workspace) => workspace.tabs.flatMap((tab) => panesOf(tab.tree)))
    .filter((pane) => agents[pane.id])
    .map((pane) => pane.id)
}

const celebrateMerges = (session: Session, entries: TaskEntry[]): void => {
  const merged = new Set(
    (session.batches ?? []).flatMap((batch) => [...batchStates(batch, entries)].filter(([, state]) => state.merged).map(([taskId]) => `${batch.id}:${taskId}`)),
  )
  const fresh = mergedSeen ? [...merged].filter((key) => !mergedSeen?.has(key)) : []
  mergedSeen = merged
  const batches = new Set(fresh.map((key) => key.split(':')[0]))
  ;(session.batches ?? []).filter((batch) => batches.has(batch.id)).forEach((batch) => requestOla(batchAgentPanes(session, batch)))
}

export const continueBatches = (): void => {
  const { session } = useSessionStore.getState()
  if (!session || (session.batches ?? []).length === 0) {
    return
  }
  const { branches } = useForgeStore.getState()
  const forgeOf = (workspace: Workspace) => {
    const key = taskForgeKey(workspace)
    return key ? branches[taskBranchKey(key.path, key.branch)] : undefined
  }
  const entries = taskEntries(session, useAgentStore.getState().agents, Date.now(), forgeOf)
  celebrateMerges(session, entries)
  const batches = (session.batches ?? []).filter((batch) => batch.autoContinue)
  if (batches.length === 0 || taskQueueFull()) {
    return
  }
  for (const batch of batches) {
    const ready = readyTasksOf(batch, entries, true)
    if (ready.length > 0) {
      startReadyBatchTasks(batch.id, ready)
    }
  }
}

export const trackBatchContinuations = (): (() => void) => {
  const stopAgents = useAgentStore.subscribe((state, previous) => {
    if (state.agents !== previous.agents) {
      continueBatches()
    }
  })
  const stopForge = useForgeStore.subscribe((state, previous) => {
    if (state.branches !== previous.branches) {
      continueBatches()
    }
  })
  const timer = window.setInterval(continueBatches, CHECK_MS)
  return () => {
    stopAgents()
    stopForge()
    window.clearInterval(timer)
  }
}
