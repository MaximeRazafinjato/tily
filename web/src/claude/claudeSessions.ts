import { askAtelier } from '../atelier/missionActions'
import { launchInPane } from '../atelier/missionLifecycle'
import { bridge } from '../bridge/bridge'
import type { HostMessageOf } from '../bridge/messages'
import { panesOf, type Pane, type Session, type SplitNode } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'

interface SessionChange {
  paneId: string
  sessionId: string | undefined
}

const panesIn = (session: Session): { pane: Pane; kept: boolean }[] =>
  session.workspaces.flatMap((workspace) =>
    workspace.tabs.flatMap((tab) => panesOf(tab.tree).map((pane) => ({ pane, kept: Boolean(workspace.mission) || Boolean(pane.chat) || workspace.task?.chatPane === pane.id }))),
  )

const applyChanges = (node: SplitNode, changes: Map<string, string | undefined>): void => {
  if ('pane' in node) {
    if (changes.has(node.pane.id)) {
      const sessionId = changes.get(node.pane.id)
      if (sessionId) {
        node.pane.claudeSession = sessionId
      } else {
        delete node.pane.claudeSession
      }
    }
    return
  }
  applyChanges(node.a, changes)
  applyChanges(node.b, changes)
}

const changeSessions = (changes: SessionChange[]): void => {
  if (changes.length === 0) {
    return
  }
  const byPane = new Map(changes.map((change) => [change.paneId, change.sessionId]))
  useSessionStore.getState().change((session) => {
    for (const tab of session.workspaces.flatMap((workspace) => workspace.tabs)) {
      applyChanges(tab.tree, byPane)
    }
  })
}

export const trackClaudeSessions = (): (() => void) =>
  useAgentStore.subscribe((state, previous) => {
    const session = useSessionStore.getState().session
    if (state.agents === previous.agents || !session) {
      return
    }
    changeSessions(
      panesIn(session).flatMap(({ pane, kept }): SessionChange[] => {
        const sessionId = state.agents[pane.id]?.sessionId
        if (sessionId && sessionId !== pane.claudeSession) {
          return [{ paneId: pane.id, sessionId }]
        }
        const exited = previous.agents[pane.id] !== undefined && state.agents[pane.id] === undefined
        return exited && !kept && pane.claudeSession ? [{ paneId: pane.id, sessionId: undefined }] : []
      }),
    )
  })

export const forgetClaudeSession = (paneId: string): void => changeSessions([{ paneId, sessionId: undefined }])

export const resumeClaudeIn = async (pane: Pane): Promise<void> => {
  if (!pane.claudeSession) {
    return
  }
  const sessionId = pane.claudeSession
  try {
    const resumed = await askAtelier<HostMessageOf<'atelier.claudeResumed'>>('atelier.claudeResumed', (request) => bridge.send({ type: 'atelier.claudeResume', request, id: sessionId }))
    launchInPane(pane, resumed.command)
  } catch (error) {
    forgetClaudeSession(pane.id)
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}
