import { bridge } from '../bridge/bridge'
import type { HostMessageOf } from '../bridge/messages'
import { missionChief, missionPanes } from '../model/missions'
import type { MissionRecurrence } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { closePaneWithoutAsking } from '../terminal/tabLifecycle'
import { askAtelier, deliverPrompt, missionWorkspace } from './missionActions'
import { missionRunning } from './missionLaunches'
import { launchInPane } from './missionLifecycle'

const SCHEDULED_KIND = 'scheduled'
const MANUAL_KIND = 'manual'
const CHIEF_LABEL = 'Chef d’orchestre'
const STILL_RUNNING = 'La mission tourne encore : arrêtez-la avant d’en lancer une nouvelle exécution.'

const recordRun = (missionId: string, at: string): void =>
  useSessionStore.getState().change((session) => {
    const mission = session.workspaces.find((workspace) => workspace.id === missionId)?.mission
    if (mission) {
      mission.lastRunUtc = at
    }
  })

export const changeRecurrence = (missionId: string, recurrence: MissionRecurrence | undefined): void =>
  useSessionStore.getState().change((session) => {
    const mission = session.workspaces.find((workspace) => workspace.id === missionId)?.mission
    if (mission) {
      mission.recurrence = recurrence
      mission.lastRunUtc = new Date().toISOString()
    }
  })

export const runMissionAgain = async (missionId: string, scheduled: boolean): Promise<void> => {
  const mission = missionWorkspace(missionId)
  const chief = mission ? missionChief(mission) : undefined
  if (!mission?.mission || !chief) {
    return
  }
  const info = mission.mission
  recordRun(missionId, new Date().toISOString())
  if (missionRunning(mission, useAgentStore.getState().agents, Date.now())) {
    if (scheduled) {
      bridge.send({ type: 'atelier.journal', path: info.folder, message: 'Exécution planifiée sautée : la mission tourne encore.' })
    } else {
      useHostStore.getState().setStatus(STILL_RUNNING, StatusLevel.Error)
    }
    return
  }
  try {
    const reran = await askAtelier<HostMessageOf<'atelier.reran'>>('atelier.reran', (request) =>
      bridge.send({ type: 'atelier.rerun', request, path: info.folder, title: info.title, body: info.objective, scope: info.kind, mode: info.autonomy, kind: scheduled ? SCHEDULED_KIND : MANUAL_KIND }),
    )
    for (const pane of missionPanes(mission).filter((candidate) => candidate.id !== chief.id)) {
      closePaneWithoutAsking(pane.id)
    }
    useSessionStore.getState().change((session) => {
      const workspace = session.workspaces.find((candidate) => candidate.id === missionId)
      if (workspace?.mission) {
        workspace.tabs = workspace.tabs.slice(0, 1).map((tab) => ({ ...tab, active: chief.id, tree: { pane: chief } }))
        delete workspace.mission.doneAtUtc
        delete workspace.mission.summary
      }
    })
    launchInPane(chief, reran.command)
    void deliverPrompt(chief.id, reran.prompt, CHIEF_LABEL, false)
    useHostStore.getState().setStatus(`Mission « ${info.title} » relancée${scheduled ? ' comme prévu' : ''}.`)
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}
