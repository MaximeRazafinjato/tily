import { withTilyServer } from './claudeCli'
import { AgentState } from '../bridge/messages'
import { createPane, findPane, SplitAxis } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { useSessionStore } from '../store/sessionStore'
import { terminalRegistry } from '../terminal/terminalRegistry'

const CLAUDE_COMMAND = 'claude'
const READY_TIMEOUT_MS = 60000
const QUIET_MS = 700
const POLL_MS = 200

const paneExists = (paneId: string): boolean => {
  const { session } = useSessionStore.getState()
  return session !== null && findPane(session, paneId) !== undefined
}

const readyToReceive = (paneId: string): boolean => {
  const agent = useAgentStore.getState().agents[paneId]
  return agent?.reported === true && agent.state !== AgentState.Waiting
}

export const awaitReadyClaude = (paneId: string, timeoutMs = READY_TIMEOUT_MS): Promise<boolean> =>
  new Promise((resolve) => {
    const started = Date.now()
    let lastOutput = started
    let stopWatching: (() => void) | null = null
    const timer = window.setInterval(() => {
      const terminal = terminalRegistry.get(paneId)?.terminal
      if (terminal && !stopWatching) {
        const subscription = terminal.onWriteParsed(() => {
          lastOutput = Date.now()
        })
        stopWatching = () => subscription.dispose()
      }
      const now = Date.now()
      const ready = terminal !== undefined && readyToReceive(paneId) && now - lastOutput >= QUIET_MS
      if (ready || now - started > timeoutMs || !paneExists(paneId)) {
        window.clearInterval(timer)
        stopWatching?.()
        resolve(ready)
      }
    }, POLL_MS)
  })

export const openClaudeBeside = async (originPaneId: string): Promise<string | null> => {
  const { session, insertPaneBeside } = useSessionStore.getState()
  const origin = session ? findPane(session, originPaneId) : undefined
  if (!origin) {
    return null
  }
  const pane = createPane(origin.path, origin.shell)
  insertPaneBeside(origin.id, SplitAxis.Horizontal, pane)
  terminalRegistry.runAtStart(pane.id, withTilyServer(CLAUDE_COMMAND))
  return (await awaitReadyClaude(pane.id)) ? pane.id : null
}
