import { useReviewStore } from '../store/reviewStore'
import { useSessionStore } from '../store/sessionStore'
import { useTaskStore } from '../store/taskStore'
import { openReview } from '../review/reviewActions'
import { joinPane } from '../terminal/terminalActions'
import { activeTab } from '../model/session'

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
