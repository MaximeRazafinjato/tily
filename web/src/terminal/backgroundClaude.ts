import { deliverPrompt } from '../atelier/missionActions'
import { createPane, DEFAULT_SHELL, tabOfPane, type Pane } from '../model/session'
import { useSessionStore } from '../store/sessionStore'
import { terminalRegistry } from './terminalRegistry'

export const openBackgroundTab = (workspaceId: string, pane: Pane): void =>
  useSessionStore.getState().change((draft) => {
    draft.workspaces.find((workspace) => workspace.id === workspaceId)?.tabs.push({ ...tabOfPane(pane), name: pane.label ?? '', manual: true })
  })

export const startBackgroundClaude = (workspaceId: string, path: string, label: string, command: string, prompt: string): Pane => {
  const pane: Pane = { ...createPane(path, DEFAULT_SHELL), label }
  openBackgroundTab(workspaceId, pane)
  terminalRegistry.runAtStart(pane.id, command)
  terminalRegistry.startDetached(pane)
  void deliverPrompt(pane.id, prompt, label)
  return pane
}
