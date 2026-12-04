import { startProfileChat } from '../chat/chatActions'
import type { ChatProfile } from '../model/chatProfile'
import { createPane, DEFAULT_SHELL, tabOfPane, type Pane } from '../model/session'
import { useSessionStore } from '../store/sessionStore'
import { terminalRegistry } from './terminalRegistry'

export const openBackgroundTab = (workspaceId: string, pane: Pane): void =>
  useSessionStore.getState().change((draft) => {
    draft.workspaces.find((workspace) => workspace.id === workspaceId)?.tabs.push({ ...tabOfPane(pane), name: pane.label ?? '', manual: true })
  })

export const startBackgroundChat = (workspaceId: string, path: string, label: string, profile: ChatProfile, prompt: string): Pane => {
  const pane: Pane = { ...createPane(path, DEFAULT_SHELL), label, chat: profile }
  openBackgroundTab(workspaceId, pane)
  terminalRegistry.startDetached(pane)
  startProfileChat(pane, prompt)
  return pane
}
