import { useEffect } from 'react'
import { launchInPane } from '../atelier/missionLifecycle'
import { chatSessionOf, markChatPane, startProfileChat, terminalCommandFor } from '../chat/chatActions'
import type { Pane } from '../model/session'
import { focusPane } from '../terminal/terminalActions'
import { ChatConversation } from './ChatConversation'

interface PaneChatProps {
  pane: Pane
  active: boolean
  onShowTerminal: () => void
}

const DEFAULT_MODE = 'default'

export function PaneChat({ pane, active, onShowTerminal }: PaneChatProps) {
  useEffect(() => {
    if (active) {
      focusPane(pane.id)
    }
  }, [active, pane.id])

  const handleResume = () => {
    const sessionId = chatSessionOf(pane.id, pane.claudeSession)
    if (sessionId) {
      startProfileChat(pane, undefined, sessionId)
    }
  }
  const handleTerminal = () => {
    const command = terminalCommandFor(pane.id, pane.claudeSession, DEFAULT_MODE)
    if (command) {
      markChatPane(pane.id, undefined)
      launchInPane(pane, command)
      onShowTerminal()
    }
  }

  return (
    <div data-pane-chat={pane.id} data-surface="paper" className="absolute inset-0 z-10 flex min-h-0 flex-col bg-tily-paper p-2">
      <ChatConversation pane={pane.id} title={pane.label ?? 'Conversation'} savedSession={pane.claudeSession} fill takesPaneFocus onResume={handleResume} onTerminal={handleTerminal} />
    </div>
  )
}
