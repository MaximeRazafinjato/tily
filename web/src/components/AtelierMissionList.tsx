import { missionsOf, openAtelierScreen, selectMission } from '../atelier/missionActions'
import { missionRunning } from '../atelier/missionLaunches'
import { AgentState, type PaneAgent } from '../bridge/messages'
import { missionAgentCount, missionState } from '../model/missions'
import type { Session, Workspace } from '../model/session'
import { closeAtelier } from '../task/atelierActions'
import { AgentStateIcon } from './AgentStateIcon'

interface AtelierMissionListProps {
  session: Session
  agents: Record<string, PaneAgent>
  now: number
}

const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'

const missionNote = (mission: Workspace, running: boolean): string => {
  const count = missionAgentCount(mission)
  if (mission.mission?.doneAtUtc) {
    return 'terminée'
  }
  return running ? (count === 0 ? 'chef seul' : `${count} ${count === 1 ? 'agent' : 'agents'}`) : 'à l’arrêt'
}

const showMission = (missionId: string): void => {
  closeAtelier()
  openAtelierScreen()
  selectMission(missionId)
}

export function AtelierMissionList({ session, agents, now }: AtelierMissionListProps) {
  const missions = missionsOf(session.workspaces)
  if (missions.length === 0) {
    return null
  }
  return (
    <div data-atelier-missions="" className="mb-[8px]">
      <div className="px-[14px] py-[4px] text-[11px] font-semibold text-tily-muted uppercase">Missions {missions.length}</div>
      {missions.map((mission) => {
        const handleShow = () => showMission(mission.id)
        return (
          <div key={mission.id} className="flex items-center gap-[10px] px-[14px] py-[5px] text-[12px] hover:bg-tily-green-hover">
            <AgentStateIcon state={missionState(mission, agents) ?? AgentState.Unknown} />
            <span className="min-w-0 flex-1 truncate text-tily-ink" data-tip={mission.mission?.objective}>
              {mission.mission?.title ?? mission.name}
            </span>
            <span className="shrink-0 text-[11px] text-tily-muted">{missionNote(mission, missionRunning(mission, agents, now))}</span>
            <button type="button" className={ACTION} onClick={handleShow}>
              Ouvrir
            </button>
          </div>
        )
      })}
    </div>
  )
}
