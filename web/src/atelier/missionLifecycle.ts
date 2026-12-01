import { bridge } from '../bridge/bridge'
import type { HostMessageOf } from '../bridge/messages'
import { missionChief, missionPanes } from '../model/missions'
import { useAgentStore } from '../store/agentStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { closeWorkspaceKeepingText } from '../terminal/tabLifecycle'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { askAtelier, deliverPrompt, missionWorkspace } from './missionActions'
import { forgetLaunch, markLaunching } from './missionLaunches'

const EXIT_SPACING_MS = 300
const CHIEF_KIND = 'chief'
const AGENT_KIND = 'agent'
const INTERRUPT = String.fromCharCode(3)
const ENTER = String.fromCharCode(13)

export const trackMissionSessions = (): (() => void) =>
  useAgentStore.subscribe((state, previous) => {
    if (state.agents === previous.agents) {
      return
    }
    const missions = useSessionStore.getState().session?.workspaces.filter((workspace) => workspace.mission) ?? []
    const changes = missions.flatMap((mission) =>
      missionPanes(mission).flatMap((pane) => {
        const sessionId = state.agents[pane.id]?.sessionId
        return sessionId && sessionId !== pane.claudeSession ? [{ paneId: pane.id, sessionId }] : []
      }),
    )
    if (changes.length === 0) {
      return
    }
    useSessionStore.getState().change((session) => {
      for (const { paneId, sessionId } of changes) {
        for (const tab of session.workspaces.filter((workspace) => workspace.mission).flatMap((workspace) => workspace.tabs)) {
          const stack = [tab.tree]
          while (stack.length > 0) {
            const node = stack.pop()!
            if ('pane' in node) {
              if (node.pane.id === paneId) {
                node.pane.claudeSession = sessionId
              }
            } else {
              stack.push(node.a, node.b)
            }
          }
        }
      }
    })
  })

const typeRaw = (paneId: string, data: string): void => {
  terminalRegistry.get(paneId)?.terminal.input(data, false)
}

export const stopMission = (missionId: string): void => {
  const mission = missionWorkspace(missionId)
  if (!mission?.mission) {
    return
  }
  const agents = useAgentStore.getState().agents
  for (const pane of missionPanes(mission).filter((candidate) => agents[candidate.id])) {
    forgetLaunch(pane.id)
    typeRaw(pane.id, INTERRUPT)
    window.setTimeout(() => typeRaw(pane.id, INTERRUPT), EXIT_SPACING_MS)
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
    for (const pane of missionPanes(mission).filter((candidate) => !agents[candidate.id])) {
      const isChief = pane.id === chief?.id
      const resumed = await askAtelier<HostMessageOf<'atelier.resumed'>>('atelier.resumed', (request) =>
        bridge.send({ type: 'atelier.resume', request, path: info.folder, title: info.title, mode: info.autonomy, id: pane.claudeSession, kind: isChief ? CHIEF_KIND : AGENT_KIND }),
      )
      markLaunching(pane.id)
      const handle = terminalRegistry.get(pane.id)
      if (handle?.started) {
        typeRaw(pane.id, resumed.command + ENTER)
      } else {
        terminalRegistry.runAtStart(pane.id, resumed.command)
        terminalRegistry.startDetached(pane)
      }
      if (resumed.prompt) {
        void deliverPrompt(pane.id, resumed.prompt, pane.label ?? info.title, false)
      }
    }
    useHostStore.getState().setStatus(`Mission « ${info.title} » reprise.`)
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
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
