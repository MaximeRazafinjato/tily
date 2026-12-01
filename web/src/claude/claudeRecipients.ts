import { AgentState, type PaneAgent } from '../bridge/messages'
import { panesOf, tabNameFor, type Session } from '../model/session'

const CLAUDE_AGENT = 'claude'

export enum RecipientPlace {
  SameTab = 0,
  SameWorkspace = 1,
  Elsewhere = 2,
}

export interface ClaudeRecipient {
  paneId: string
  workspaceName: string
  tabName: string
  state: AgentState
  place: RecipientPlace
}

export const claudeRecipients = (session: Session, agents: Record<string, PaneAgent>, originPaneId: string | null): ClaudeRecipient[] => {
  const originWorkspace = session.workspaces.find((workspace) => workspace.tabs.some((tab) => panesOf(tab.tree).some((pane) => pane.id === originPaneId)))
  const originTab = originWorkspace?.tabs.find((tab) => panesOf(tab.tree).some((pane) => pane.id === originPaneId))
  const recipients = session.workspaces.flatMap((workspace) =>
    workspace.tabs.flatMap((tab) =>
      panesOf(tab.tree)
        .filter((pane) => agents[pane.id]?.agent === CLAUDE_AGENT)
        .map((pane) => ({
          paneId: pane.id,
          workspaceName: workspace.name,
          tabName: tabNameFor(tab, pane.id, pane.path),
          state: agents[pane.id].state,
          place: tab === originTab ? RecipientPlace.SameTab : workspace === originWorkspace ? RecipientPlace.SameWorkspace : RecipientPlace.Elsewhere,
        })),
    ),
  )
  return recipients.map((recipient, index) => ({ recipient, index })).sort((a, b) => a.recipient.place - b.recipient.place || a.index - b.index).map(({ recipient }) => recipient)
}

export const recipientLabel = (recipient: ClaudeRecipient): string =>
  recipient.place === RecipientPlace.SameTab ? `${recipient.tabName} · cet onglet` : recipient.place === RecipientPlace.SameWorkspace ? recipient.tabName : `${recipient.workspaceName} › ${recipient.tabName}`
