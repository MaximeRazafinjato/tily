import { missionContaining } from '../model/missions'
import { panesOf } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { useSessionStore } from '../store/sessionStore'
import { chatSessionOf, isChatPane, permissionModeOf, sendChat, startChat, startProfileChat } from './chatActions'

const DEFAULT_MODE = 'default'

const resumeWithMessage = (paneId: string, text: string): boolean => {
  const workspaces = useSessionStore.getState().session?.workspaces ?? []
  const workspace = workspaces.find((candidate) => candidate.tabs.some((tab) => panesOf(tab.tree).some((pane) => pane.id === paneId)))
  const pane = workspace?.tabs.flatMap((tab) => panesOf(tab.tree)).find((candidate) => candidate.id === paneId)
  if (!workspace || !pane) {
    return false
  }
  const task = workspace.task?.chatPane === paneId ? workspace.task : undefined
  const mission = missionContaining(workspaces, paneId)?.mission
  const sessionId = chatSessionOf(paneId, task?.conversation ?? pane.claudeSession)
  if (task) {
    startChat(paneId, task.worktree ?? task.repository, task.chatMode ?? DEFAULT_MODE, text, sessionId)
  } else if (mission) {
    startChat(paneId, mission.folder, permissionModeOf(mission.autonomy, false), text, sessionId)
  } else if (pane.chat) {
    startProfileChat(pane, text, sessionId)
  } else {
    return false
  }
  return true
}

export const sendToConversation = (paneId: string, text: string): boolean => {
  if (isChatPane(paneId)) {
    sendChat(paneId, text)
    return true
  }
  return !useAgentStore.getState().agents[paneId] && resumeWithMessage(paneId, text)
}
