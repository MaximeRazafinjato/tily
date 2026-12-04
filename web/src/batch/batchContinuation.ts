import { readyTasksOf } from '../model/batches'
import type { Workspace } from '../model/session'
import { taskBranchKey, useForgeStore } from '../store/forgeStore'
import { taskEntries, taskForgeKey } from '../model/tasks'
import { useAgentStore } from '../store/agentStore'
import { useSessionStore } from '../store/sessionStore'
import { taskQueueFull } from '../task/taskQueue'
import { startReadyBatchTasks } from './batchActions'

const CHECK_MS = 30_000

export const continueBatches = (): void => {
  const { session } = useSessionStore.getState()
  const batches = (session?.batches ?? []).filter((batch) => batch.autoContinue)
  if (!session || batches.length === 0 || taskQueueFull()) {
    return
  }
  const { branches } = useForgeStore.getState()
  const forgeOf = (workspace: Workspace) => {
    const key = taskForgeKey(workspace)
    return key ? branches[taskBranchKey(key.path, key.branch)] : undefined
  }
  const entries = taskEntries(session, useAgentStore.getState().agents, Date.now(), forgeOf)
  for (const batch of batches) {
    const ready = readyTasksOf(batch, entries)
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
