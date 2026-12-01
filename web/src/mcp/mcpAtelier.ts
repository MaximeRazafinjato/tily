import { askAtelier, deliverPrompt, typeToClaude } from '../atelier/missionActions'
import { markLaunching } from '../atelier/missionLaunches'
import { bridge } from '../bridge/bridge'
import { AgentState, type HostMessageOf, type PaneAgent } from '../bridge/messages'
import { missionContaining, missionPanes, missionTree, sameAgentName } from '../model/missions'
import { createOwnedPane, DEFAULT_SHELL, folderName, panesOf, type Pane, type Workspace } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { closePaneWithoutAsking } from '../terminal/tabLifecycle'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { flagArgument, numberArgument, textArgument, type McpArguments } from './mcpArguments'
import { requireSession } from './mcpPanes'

const MAX_AGENTS = 12
const POLL_MS = 500
const SECOND_MS = 1000
const TURN_START_MS = 20_000
const DEFAULT_WAIT_SECONDS = 600
const MAX_WAIT_SECONDS = 1800
const JOURNAL_SUMMARY_CHARS = 300
const STARTING = 'starting'
const NOT_IN_MISSION = 'Ce pane n’appartient à aucune mission de l’Atelier : ces outils servent au chef d’orchestre d’une mission lancée depuis l’écran Atelier de Tily, et à ses agents.'

const pendingPrompts = new Set<string>()
const awaitingTurn = new Map<string, number>()

interface MissionAgentView {
  name: string
  pane: string
  role: 'chef' | 'agent'
  state: AgentState | typeof STARTING
  question?: string
  detail?: string
  summary?: string
  started: boolean
}

enum WaitOutcome {
  Ready = 'ready',
  Timeout = 'timeout',
}

const missionOf = (paneId: string | undefined): Workspace => {
  const mission = paneId ? missionContaining(requireSession().workspaces, paneId) : undefined
  if (!mission?.mission) {
    throw new Error(NOT_IN_MISSION)
  }
  return mission
}

const freshMission = (missionId: string): Workspace | undefined => useSessionStore.getState().session?.workspaces.find((workspace) => workspace.id === missionId && workspace.mission)

const agentName = (pane: Pane): string => pane.label ?? folderName(pane.path)

const agentView = (pane: Pane, chief: boolean, agents: Record<string, PaneAgent>): MissionAgentView => {
  const agent = agents[pane.id]
  return {
    name: agentName(pane),
    pane: pane.id,
    role: chief ? 'chef' : 'agent',
    state: pendingPrompts.has(pane.id) ? STARTING : (agent?.state ?? AgentState.Unknown),
    ...(agent?.state === AgentState.Waiting && agent.message ? { question: agent.message } : {}),
    ...(agent?.state === AgentState.Waiting && agent.detail ? { detail: agent.detail } : {}),
    ...(agent?.state === AgentState.Error && agent.message ? { detail: agent.message } : {}),
    ...(agent?.state === AgentState.Done && agent.detail ? { summary: agent.detail } : {}),
    started: terminalRegistry.get(pane.id)?.started ?? false,
  }
}

const viewsOf = (mission: Workspace): MissionAgentView[] => {
  const agents = useAgentStore.getState().agents
  return missionPanes(mission).map((pane, index) => agentView(pane, index === 0, agents))
}

const requireAgent = (mission: Workspace, name: string | undefined): Pane => {
  if (!name) {
    throw new Error('Indiquez l’agent visé, par son nom.')
  }
  const pane = missionPanes(mission).find((candidate) => sameAgentName(candidate.label, name))
  if (!pane) {
    throw new Error(`Agent inconnu : « ${name} ». Agents de la mission : ${missionPanes(mission).slice(1).map(agentName).join(', ') || 'aucun'}.`)
  }
  return pane
}

const isBusy = (pane: Pane, agents: Record<string, PaneAgent>): boolean => {
  if (pendingPrompts.has(pane.id)) {
    return true
  }
  const state = agents[pane.id]?.state
  const since = awaitingTurn.get(pane.id)
  if (since !== undefined) {
    if (state !== AgentState.Working && Date.now() - since < TURN_START_MS) {
      return true
    }
    awaitingTurn.delete(pane.id)
  }
  return state === AgentState.Working
}

const regrid = (missionId: string, keep: (pane: Pane) => boolean, added?: Pane): void =>
  useSessionStore.getState().change((session) => {
    const tab = session.workspaces.find((workspace) => workspace.id === missionId)?.tabs[0]
    if (tab) {
      tab.tree = missionTree([...panesOf(tab.tree).filter(keep), ...(added ? [added] : [])])
    }
  })

export const missionInfo = (caller: string | undefined): unknown => {
  const mission = missionOf(caller)
  const info = mission.mission!
  return {
    title: info.title,
    objective: info.objective,
    kind: info.kind,
    autonomy: info.autonomy,
    folder: info.folder,
    results: `${info.folder}\\résultats`,
    ...(info.doneAtUtc ? { doneAtUtc: info.doneAtUtc, summary: info.summary } : {}),
    agents: viewsOf(mission),
  }
}

export const missionAgents = (caller: string | undefined): unknown => ({ agents: viewsOf(missionOf(caller)) })

export const startAgent = async (values: McpArguments, caller: string | undefined): Promise<unknown> => {
  const mission = missionOf(caller)
  const info = mission.mission!
  const name = textArgument(values, 'name')?.trim()
  const brief = textArgument(values, 'brief')?.trim()
  if (!name || !brief) {
    throw new Error('Donnez un nom et une consigne à l’agent.')
  }
  const panes = missionPanes(mission)
  if (panes.length - 1 >= MAX_AGENTS) {
    throw new Error(`Une mission compte au plus ${MAX_AGENTS} agents : arrêtez-en un avec tily_agent_stop.`)
  }
  if (panes.some((pane) => sameAgentName(pane.label, name))) {
    throw new Error(`Un agent s’appelle déjà « ${name} » : choisissez un autre nom.`)
  }
  const created = await askAtelier<HostMessageOf<'atelier.agentCreated'>>('atelier.agentCreated', (request) =>
    bridge.send({ type: 'atelier.agent', request, path: info.folder, title: info.title, name, body: brief, mode: info.autonomy }),
  )
  const pane: Pane = { ...createOwnedPane(info.folder, DEFAULT_SHELL, caller!), label: created.name }
  regrid(mission.id, () => true, pane)
  terminalRegistry.runAtStart(pane.id, created.command)
  terminalRegistry.startDetached(pane)
  pendingPrompts.add(pane.id)
  markLaunching(pane.id)
  void deliverPrompt(pane.id, created.prompt, created.name, false).then((delivered) => {
    pendingPrompts.delete(pane.id)
    if (delivered) {
      awaitingTurn.set(pane.id, Date.now())
    }
  })
  return {
    agent: created.name,
    pane: pane.id,
    folder: created.folder,
    message: `Agent « ${created.name} » lancé : Tily lui remet sa consigne dès que Claude Code est prêt. Suivez-le avec tily_agent_wait.`,
  }
}

export const messageAgent = (values: McpArguments, caller: string | undefined): unknown => {
  const mission = missionOf(caller)
  const pane = requireAgent(mission, textArgument(values, 'agent'))
  const message = textArgument(values, 'message')?.trim()
  if (!message) {
    throw new Error('Indiquez le message à envoyer.')
  }
  if (pane.id === caller) {
    throw new Error('Ce pane est le vôtre : écrivez à un autre agent de la mission.')
  }
  if (pendingPrompts.has(pane.id)) {
    throw new Error(`« ${agentName(pane)} » n’a pas encore reçu sa consigne : attendez-le avec tily_agent_wait avant de lui écrire.`)
  }
  if (!terminalRegistry.get(pane.id)?.started || !typeToClaude(pane.id, message)) {
    throw new Error(`Le terminal de « ${agentName(pane)} » n’a pas démarré.`)
  }
  awaitingTurn.set(pane.id, Date.now())
  return { agent: agentName(pane), pane: pane.id, delivered: true }
}

export const waitAgents = async (values: McpArguments, caller: string | undefined): Promise<unknown> => {
  const mission = missionOf(caller)
  const names = textArgument(values, 'agents')?.split(',').map((name) => name.trim()).filter(Boolean) ?? []
  const targets = names.length > 0 ? names.map((name) => requireAgent(mission, name)) : missionPanes(mission).slice(1)
  if (targets.length === 0) {
    throw new Error('La mission n’a encore aucun agent : lancez-en avec tily_agent_start.')
  }
  const all = flagArgument(values, 'all')
  const timeoutMs = Math.min(Math.max(numberArgument(values, 'timeoutSeconds') ?? DEFAULT_WAIT_SECONDS, 1), MAX_WAIT_SECONDS) * SECOND_MS
  const startedAt = Date.now()
  const present = (pane: Pane): boolean => Boolean(freshMission(mission.id) && missionPanes(freshMission(mission.id)!).some((candidate) => candidate.id === pane.id))
  const settled = (): boolean => {
    const agents = useAgentStore.getState().agents
    const free = targets.map((pane) => !present(pane) || !isBusy(pane, agents))
    return all ? free.every(Boolean) : free.some(Boolean)
  }
  while (!settled() && Date.now() - startedAt < timeoutMs) {
    await new Promise((resolve) => setTimeout(resolve, POLL_MS))
  }
  const current = freshMission(mission.id) ?? mission
  const views = viewsOf(current)
  return {
    outcome: settled() ? WaitOutcome.Ready : WaitOutcome.Timeout,
    waitedMs: Date.now() - startedAt,
    agents: targets.map((pane) => views.find((view) => view.pane === pane.id) ?? { name: agentName(pane), pane: pane.id, state: 'stopped' }),
  }
}

export const stopAgent = (values: McpArguments, caller: string | undefined): unknown => {
  const mission = missionOf(caller)
  const pane = requireAgent(mission, textArgument(values, 'agent'))
  if (pane.id === missionPanes(mission)[0]?.id) {
    throw new Error('Le chef d’orchestre ne s’arrête pas par cet outil : terminez la mission avec tily_mission_done.')
  }
  pendingPrompts.delete(pane.id)
  awaitingTurn.delete(pane.id)
  closePaneWithoutAsking(pane.id)
  regrid(mission.id, (candidate) => candidate.id !== pane.id)
  bridge.send({ type: 'atelier.journal', path: mission.mission!.folder, message: `Agent arrêté : ${agentName(pane)}` })
  return { agent: agentName(pane), stopped: true }
}

export const finishMission = (values: McpArguments, caller: string | undefined): unknown => {
  const mission = missionOf(caller)
  const summary = textArgument(values, 'summary')?.trim()
  if (!summary) {
    throw new Error('Donnez un résumé de la mission.')
  }
  const doneAtUtc = new Date().toISOString()
  useSessionStore.getState().change((session) => {
    const target = session.workspaces.find((workspace) => workspace.id === mission.id)?.mission
    if (target) {
      target.doneAtUtc = doneAtUtc
      target.summary = summary
    }
  })
  bridge.send({ type: 'atelier.journal', path: mission.mission!.folder, message: `Mission terminée : ${summary.slice(0, JOURNAL_SUMMARY_CHARS)}` })
  useHostStore.getState().setStatus(`Mission « ${mission.mission!.title} » terminée.`)
  return { mission: mission.mission!.title, doneAtUtc }
}
