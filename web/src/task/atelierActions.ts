import { useReviewStore } from '../store/reviewStore'
import { useSessionStore } from '../store/sessionStore'
import { useTaskStore } from '../store/taskStore'
import { openReview } from '../review/reviewActions'
import { joinPane } from '../terminal/terminalActions'
import { activeTab } from '../model/session'
import { taskForgeKey } from '../model/tasks'
import { openMergeRequest, requestBranchMergeRequests } from '../forge/mergeRequestActions'
import { requestWorktreeRemoval } from '../worktree/worktreeActions'

const workspaceOf = (workspaceId: string) => useSessionStore.getState().session?.workspaces.find((workspace) => workspace.id === workspaceId)

export const closeAtelier = (): void => useTaskStore.getState().setAtelierOpen(false)

export const toggleAtelier = (): void => {
  const { atelierOpen, setAtelierOpen } = useTaskStore.getState()
  if (!atelierOpen) {
    useReviewStore.getState().close()
  }
  setAtelierOpen(!atelierOpen)
}

export const joinTask = (workspaceId: string, agentPane?: string): void => {
  const workspace = workspaceOf(workspaceId)
  if (!workspace) {
    return
  }
  closeAtelier()
  joinPane(agentPane ?? activeTab(workspace).active)
}

export const cleanTask = (workspaceId: string): void => {
  const task = workspaceOf(workspaceId)?.task
  if (task?.worktree) {
    closeAtelier()
    requestWorktreeRemoval(task.worktree, task.branch, task.issue ? { issue: task.issue, closeIssue: true } : {})
  }
}

export const openTaskMergeRequest = (url: string): void => openMergeRequest(url, false)

export const requestTaskMergeRequests = (): void =>
  useSessionStore
    .getState()
    .session?.workspaces.map(taskForgeKey)
    .forEach((key) => key && requestBranchMergeRequests(key.path, key.branch, false, true))

export const reviewTask = (workspaceId: string, agentPane?: string): void => {
  const workspace = workspaceOf(workspaceId)
  if (!workspace) {
    return
  }
  const paneId = agentPane ?? activeTab(workspace).active
  closeAtelier()
  useSessionStore.getState().selectPane(paneId)
  openReview(paneId)
}
