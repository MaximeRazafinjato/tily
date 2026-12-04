import { bridge } from '../bridge/bridge'
import { chatSessionOf, isChatPane, permissionModeOf, stopChat, terminalCommandFor } from '../chat/chatActions'
import type { HostMessageOf } from '../bridge/messages'
import { missionChief, missionPanes } from '../model/missions'
import type { Pane } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { commandTracking } from '../terminal/commandOutput'
import { closeWorkspaceKeepingText } from '../terminal/tabLifecycle'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { askAtelier, missionWorkspace } from './missionActions'
import { startMissionChat } from './missionChats'
import { forgetLaunch, markLaunching } from './missionLaunches'

const EXIT_SPACING_MS = 300
const EXIT_ATTEMPTS = 6
const CLEAR_LINE_MS = 400
const CHIEF_KIND = 'chief'
const AGENT_KIND = 'agent'
const INTERRUPT = String.fromCharCode(3)
const ENTER = String.fromCharCode(13)

const typeRaw = (paneId: string, data: string): void => {
  terminalRegistry.get(paneId)?.terminal.input(data, false)
}

export const launchInPane = (pane: Pane, command: string): void => {
  markLaunching(pane.id)
  const handle = terminalRegistry.get(pane.id)
  if (handle?.started && commandTracking(handle.terminal).running) {
    typeRaw(pane.id, INTERRUPT)
    window.setTimeout(() => typeRaw(pane.id, command + ENTER), CLEAR_LINE_MS)
  } else if (handle?.started) {
    typeRaw(pane.id, command + ENTER)
  } else {
    terminalRegistry.runAtStart(pane.id, command)
    terminalRegistry.startDetached(pane)
  }
}

const quitClaude = (paneId: string, attempt: number): void => {
  if (attempt >= EXIT_ATTEMPTS || !useAgentStore.getState().agents[paneId]) {
    return
  }
  typeRaw(paneId, INTERRUPT)
  window.setTimeout(() => quitClaude(paneId, attempt + 1), EXIT_SPACING_MS)
}

export const stopMission = (missionId: string): void => {
  const mission = missionWorkspace(missionId)
  if (!mission?.mission) {
    return
  }
  const agents = useAgentStore.getState().agents
  for (const pane of missionPanes(mission)) {
    forgetLaunch(pane.id)
    if (isChatPane(pane.id)) {
      stopChat(pane.id)
    } else if (agents[pane.id]) {
      quitClaude(pane.id, 0)
    }
  }
  bridge.send({ type: 'atelier.journal', path: mission.mission.folder, message: 'Mission arrêtée.' })
  useHostStore.getState().setStatus(`Mission « ${mission.mission.title} » arrêtée : reprenez-la quand vous voulez.`)
}

export const resumeMission = async (missionId: string): Promise<void> => {
  const mission = missionWorkspace(missionId)
  if (!mission?.mission) {
    return
  }
  const info = mission.mission
  const chief = missionChief(mission)
  const agents = useAgentStore.getState().agents
  try {
    for (const pane of missionPanes(mission).filter((candidate) => !agents[candidate.id] && !isChatPane(candidate.id))) {
      const isChief = pane.id === chief?.id
      const resumed = await askAtelier<HostMessageOf<'atelier.resumed'>>('atelier.resumed', (request) =>
        bridge.send({ type: 'atelier.resume', request, path: info.folder, title: info.title, body: info.objective, scope: info.kind, mode: info.autonomy, id: chatSessionOf(pane.id, pane.claudeSession), kind: isChief ? CHIEF_KIND : AGENT_KIND }),
      )
      startMissionChat(pane.id, info.folder, info.autonomy, resumed.prompt, resumed.session)
    }
    useHostStore.getState().setStatus(`Mission « ${info.title} » reprise.`)
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}

export const resumeMissionAgent = (missionId: string, pane: Pane): void => {
  const info = missionWorkspace(missionId)?.mission
  const sessionId = chatSessionOf(pane.id, pane.claudeSession)
  if (info && sessionId) {
    startMissionChat(pane.id, info.folder, info.autonomy, undefined, sessionId)
  }
}

export const openMissionAgentInTerminal = (missionId: string, pane: Pane): boolean => {
  const info = missionWorkspace(missionId)?.mission
  const command = info ? terminalCommandFor(pane.id, pane.claudeSession, permissionModeOf(info.autonomy, false)) : undefined
  if (!command) {
    return false
  }
  launchInPane(pane, command)
  return true
}

export const closeMission = (missionId: string): void => {
  const mission = missionWorkspace(missionId)
  if (!mission?.mission) {
    return
  }
  const folder = mission.mission.folder
  closeWorkspaceKeepingText(missionId, `Fermer la mission « ${mission.mission.title} » ? Son dossier reste dans ${folder}.`, () =>
    bridge.send({ type: 'atelier.journal', path: folder, message: 'Mission fermée dans Tily.' }),
  )
}
