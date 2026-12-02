import { deliverPrompt, typeToClaude } from '../atelier/missionActions'
import { launchInPane } from '../atelier/missionLifecycle'
import { bridge } from '../bridge/bridge'
import { AgentState, type HostMessageOf } from '../bridge/messages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { activeWorkspace, createPane, DEFAULT_SHELL, panesOf, tabOfPane, type Pane, type Workspace } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useReviewStore } from '../store/reviewStore'
import { useSessionStore } from '../store/sessionStore'
import { terminalRegistry } from '../terminal/terminalRegistry'

const REPLY_TIMEOUT_MS = 30_000
const LAUNCHED = 'Relecteur lancé dans un onglet de ce workspace : ses suggestions arrivent dans les remarques.'

type Reviewer = HostMessageOf<'review.reviewer'>

const askReviewer = (root: string): Promise<Reviewer> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas pu préparer la relecture à temps.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type !== 'review.reviewer' && type !== 'review.failed') {
        return
      }
      clearTimeout(timer)
      stop()
      if (type === 'review.failed') {
        reject(new Error((message as { message: string }).message))
      } else {
        resolve(message as Reviewer)
      }
    })
    bridge.send({ type: 'review.reviewer', request, path: root })
  })

const workspaceOf = (paneId: string | null): Workspace | undefined => {
  const { session } = useSessionStore.getState()
  if (!session) {
    return undefined
  }
  return session.workspaces.find((workspace) => workspace.tabs.some((tab) => panesOf(tab.tree).some((pane) => pane.id === paneId))) ?? activeWorkspace(session)
}

const reviewerPane = (workspace: Workspace, label: string): Pane | undefined =>
  workspace.tabs.flatMap((tab) => panesOf(tab.tree)).find((pane) => pane.label === label)

const openBackgroundTab = (workspaceId: string, pane: Pane): void =>
  useSessionStore.getState().change((draft) => {
    draft.workspaces.find((workspace) => workspace.id === workspaceId)?.tabs.push({ ...tabOfPane(pane), name: pane.label ?? '', manual: true })
  })

const relaunch = (pane: Pane, reviewer: Reviewer): void => {
  const agent = useAgentStore.getState().agents[pane.id]
  if (agent?.state === AgentState.Working) {
    useHostStore.getState().setStatus('Le relecteur relit encore : attendez la fin de sa relecture.')
    return
  }
  if (agent?.state === AgentState.Waiting) {
    useHostStore.getState().setStatus('Le relecteur attend une réponse de votre part : rejoignez son onglet « Relecteur ».')
    return
  }
  if (agent) {
    typeToClaude(pane.id, reviewer.prompt)
    useHostStore.getState().setStatus('Relecture redemandée au relecteur : ses suggestions arrivent dans les remarques.')
    return
  }
  launchInPane(pane, reviewer.command)
  void deliverPrompt(pane.id, reviewer.prompt, reviewer.label)
  useHostStore.getState().setStatus(LAUNCHED)
}

export const askClaudeReviewer = async (): Promise<void> => {
  const { summary, originPaneId } = useReviewStore.getState()
  const workspace = workspaceOf(originPaneId)
  if (!summary || !workspace) {
    return
  }
  try {
    const reviewer = await askReviewer(summary.root)
    const existing = reviewerPane(workspace, reviewer.label)
    if (existing) {
      relaunch(existing, reviewer)
      return
    }
    const pane: Pane = { ...createPane(summary.root, DEFAULT_SHELL), label: reviewer.label }
    openBackgroundTab(workspace.id, pane)
    terminalRegistry.runAtStart(pane.id, reviewer.command)
    terminalRegistry.startDetached(pane)
    void deliverPrompt(pane.id, reviewer.prompt, reviewer.label)
    useHostStore.getState().setStatus(LAUNCHED)
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}
