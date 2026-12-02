import { askAtelier } from '../atelier/missionActions'
import { bridge } from '../bridge/bridge'
import { MergeRequestState } from '../bridge/forgeMessages'
import type { HostMessageOf } from '../bridge/messages'
import { activePane, createWorkspace, DEFAULT_SHELL, panesOf, type DoneTask, type Session, type Workspace } from '../model/session'
import { mergeRequestOf } from '../model/tasks'
import { useAgentStore } from '../store/agentStore'
import { taskBranchKey, useForgeStore } from '../store/forgeStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { useTaskStore } from '../store/taskStore'
import { terminalRegistry } from '../terminal/terminalRegistry'

const MAX_DONE = 50

const samePath = (first: string, second: string): boolean => first.replace(/[\\/]+$/, '').toLowerCase() === second.replace(/[\\/]+$/, '').toLowerCase()

const conversationOf = (workspace: Workspace): string | undefined => {
  const agents = useAgentStore.getState().agents
  const panes = workspace.tabs.flatMap((tab) => panesOf(tab.tree))
  return panes.map((pane) => agents[pane.id]?.sessionId ?? pane.claudeSession).find(Boolean) ?? workspace.task?.conversation
}

const doneTaskOf = (workspace: Workspace): DoneTask | null => {
  const task = workspace.task
  if (!task) {
    return null
  }
  const forge = task.worktree ? useForgeStore.getState().branches[taskBranchKey(task.worktree, task.branch)] : undefined
  const mergeRequest = mergeRequestOf(forge)
  const conversation = conversationOf(workspace)
  return {
    id: task.id,
    title: task.title,
    brief: task.brief,
    branch: task.branch,
    repository: task.repository,
    ...(task.issue ? { issue: task.issue } : {}),
    ...(mergeRequest ? { mergeRequest: mergeRequest.reference, mergeRequestUrl: mergeRequest.url } : {}),
    merged: mergeRequest?.state === MergeRequestState.Merged,
    ...(conversation ? { conversation } : {}),
    steps: task.steps?.length ?? 0,
    stepsDone: task.steps?.filter((step) => step.done).length ?? 0,
    createdAtUtc: task.createdAtUtc,
    finishedAtUtc: new Date().toISOString(),
  }
}

export const archiveTasksOf = (worktree: string): void =>
  useSessionStore.getState().change((session) => {
    const finished = session.workspaces.filter((workspace) => workspace.task?.worktree && samePath(workspace.task.worktree, worktree))
    const done = finished.flatMap((workspace) => doneTaskOf(workspace) ?? [])
    if (done.length === 0) {
      return
    }
    const ids = new Set(done.map((task) => task.id))
    session.doneTasks = [...done, ...(session.doneTasks ?? []).filter((task) => !ids.has(task.id))].slice(0, MAX_DONE)
    finished.forEach((workspace) => delete workspace.task)
  })

const rememberConversations = (session: Session): void => {
  const agents = useAgentStore.getState().agents
  const updates = session.workspaces.flatMap((workspace) => {
    const sessionId = workspace.task ? workspace.tabs.flatMap((tab) => panesOf(tab.tree)).map((pane) => agents[pane.id]?.sessionId).find(Boolean) : undefined
    return sessionId && workspace.task && workspace.task.conversation !== sessionId ? [{ id: workspace.id, sessionId }] : []
  })
  if (updates.length > 0) {
    useSessionStore.getState().change((draft) =>
      updates.forEach(({ id, sessionId }) => {
        const task = draft.workspaces.find((workspace) => workspace.id === id)?.task
        if (task) {
          task.conversation = sessionId
        }
      }),
    )
  }
}

export const trackTaskConversations = (): (() => void) =>
  useAgentStore.subscribe((state, previous) => {
    const session = useSessionStore.getState().session
    if (session && state.agents !== previous.agents) {
      rememberConversations(session)
    }
  })

export const forgetDoneTask = (id: string): void =>
  useSessionStore.getState().change((session) => {
    session.doneTasks = (session.doneTasks ?? []).filter((task) => task.id !== id)
  })

export const resumeDoneTask = async (id: string): Promise<void> => {
  const done = useSessionStore.getState().session?.doneTasks?.find((task) => task.id === id)
  if (!done?.conversation) {
    return
  }
  const conversation = done.conversation
  try {
    const resumed = await askAtelier<HostMessageOf<'atelier.claudeResumed'>>('atelier.claudeResumed', (request) => bridge.send({ type: 'atelier.claudeResume', request, id: conversation }))
    const workspace = createWorkspace(done.title, done.repository, DEFAULT_SHELL)
    terminalRegistry.runAtStart(activePane(workspace.tabs[0]).id, resumed.command)
    useSessionStore.getState().change((session) => {
      session.workspaces.push(workspace)
      session.active = workspace.id
    })
    useTaskStore.getState().setAtelierOpen(false)
    useHostStore.getState().setStatus(`Conversation de « ${done.title} » reprise dans ${done.repository}.`)
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}
