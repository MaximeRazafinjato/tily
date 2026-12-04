import { useEffect, useState, type ReactNode } from 'react'
import { missionsOf, openNewMission, selectMission } from '../atelier/missionActions'
import { missionRunning } from '../atelier/missionLaunches'
import { closeMission, resumeMission, stopMission } from '../atelier/missionLifecycle'
import { openPreview } from '../preview/previewActions'
import { LazyFilePreview } from './LazyFilePreview'
import { MissionConversations } from './MissionConversations'
import { MissionScheduleEditor } from './MissionScheduleEditor'
import { runMissionAgain } from '../atelier/missionRuns'
import { bridge } from '../bridge/bridge'
import { AgentState } from '../bridge/messages'
import { openSendToClaude } from '../claude/claudeSendActions'
import { missionAgentCount, missionChief, missionState, recurrenceLabel } from '../model/missions'
import { MissionAutonomy, MissionKind, type Workspace } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { useAtelierStore } from '../store/atelierStore'
import { useSessionStore } from '../store/sessionStore'
import { AgentStateIcon } from './AgentStateIcon'
import { FileExplorer } from './FileExplorer'

interface AtelierScreenProps {
  renderPanes: (mission: Workspace) => ReactNode
  onOpenTerminal: (path: string) => void
}

const KIND_LABELS: Record<MissionKind, string> = {
  [MissionKind.Research]: 'recherche',
  [MissionKind.Tool]: 'outil',
}

const AUTONOMY_LABELS: Record<MissionAutonomy, string> = {
  [MissionAutonomy.All]: 'autonomie : tout',
  [MissionAutonomy.Edits]: 'autonomie : modifications',
  [MissionAutonomy.Ask]: 'autonomie : sur demande',
}

const CHIP = 'shrink-0 rounded-full border border-tily-line px-[8px] py-[1px] text-[11px] text-tily-ink-soft'
const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'
const PRIMARY = 'cursor-pointer rounded border border-tily-green px-[10px] py-[3px] text-[12px] text-tily-green-deep hover:bg-tily-green-soft'

const CLOCK_MS = 5000

const agentPlural = (count: number): string => (count === 0 ? 'chef seul' : count === 1 ? '1 agent' : `${count} agents`)

const rowNote = (mission: Workspace, running: boolean): string => (mission.mission?.doneAtUtc ? 'terminée' : running ? agentPlural(missionAgentCount(mission)) : 'à l’arrêt')

function MissionRow({ mission, selected, state, running }: { mission: Workspace; selected: boolean; state: AgentState | undefined; running: boolean }) {
  const handleSelect = () => selectMission(mission.id)
  return (
    <button
      type="button"
      role="option"
      aria-selected={selected}
      data-mission-row={mission.id}
      className={`flex w-full cursor-pointer items-center gap-[8px] rounded-md px-[8px] py-[5px] text-left text-[12px] ${selected ? 'bg-tily-green-soft text-tily-ink' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`}
      onClick={handleSelect}
    >
      <AgentStateIcon state={state ?? AgentState.Unknown} />
      <span className="min-w-0 flex-1 truncate">{mission.mission?.title ?? mission.name}</span>
      <span className="shrink-0 text-[11px] text-tily-muted">{rowNote(mission, running)}</span>
    </button>
  )
}

export function AtelierScreen({ renderPanes, onOpenTerminal }: AtelierScreenProps) {
  const session = useSessionStore((state) => state.session)
  const agents = useAgentStore((state) => state.agents)
  const missionId = useAtelierStore((state) => state.missionId)
  const [now, setNow] = useState(() => Date.now())
  const missions = session ? missionsOf(session.workspaces) : []
  const current = missions.find((mission) => mission.id === missionId) ?? missions[0]
  const info = current?.mission
  const chief = current ? missionChief(current) : undefined
  const handleMessage = () => chief && openSendToClaude(chief.id)
  const handleReveal = () => info && bridge.send({ type: 'files.reveal', path: info.folder })
  const handleJournal = () => info && openPreview(`${info.folder}\\journal.md`)
  const running = current ? missionRunning(current, agents, now) : false
  const handleStop = () => current && stopMission(current.id)
  const handleResume = () => current && void resumeMission(current.id)
  const handleClose = () => current && closeMission(current.id)
  const [scheduling, setScheduling] = useState(false)
  const recurrence = recurrenceLabel(info?.recurrence)
  const handleRunAgain = () => current && void runMissionAgain(current.id, false)
  const handleSchedule = () => setScheduling((open) => !open)
  const handleScheduleClosed = () => setScheduling(false)

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), CLOCK_MS)
    return () => window.clearInterval(timer)
  }, [])

  return (
    <div data-atelier-screen="" className="flex min-h-0 flex-1">
      <aside aria-label="Missions" data-surface="paper" className="flex w-[260px] shrink-0 flex-col border-r border-tily-line bg-tily-paper">
        <div className="flex h-[36px] shrink-0 items-center gap-2 px-3">
          <span className="flex-1 text-[11px] font-semibold text-tily-muted uppercase">Missions</span>
          <button type="button" className={PRIMARY} data-tip="Nouvelle mission" onClick={openNewMission}>
            + Nouvelle
          </button>
        </div>
        <div role="listbox" aria-label="Missions" className="flex min-h-0 flex-1 flex-col gap-[2px] overflow-y-auto px-2 pb-2">
          {missions.length === 0 && <p className="px-2 py-2 text-[12px] text-tily-muted">Aucune mission. Confiez un objectif à une équipe d’agents menée par un Claude chef d’orchestre.</p>}
          {missions.map((mission) => (
            <MissionRow key={mission.id} mission={mission} selected={mission.id === current?.id} state={missionState(mission, agents)} running={missionRunning(mission, agents, now)} />
          ))}
        </div>
      </aside>
      <main className="flex min-w-0 flex-1 flex-col">
        {current && info ? (
          <>
            <header className="flex h-[40px] shrink-0 items-center gap-[8px] border-b border-tily-line px-3">
              <span className="min-w-0 truncate text-[14px] font-semibold text-tily-ink" data-tip={info.objective}>
                {info.title}
              </span>
              <span className={CHIP}>{KIND_LABELS[info.kind]}</span>
              <span className={CHIP}>{AUTONOMY_LABELS[info.autonomy]}</span>
              <button type="button" data-mission-recurrence="" className={`${CHIP} cursor-pointer hover:bg-tily-green-hover`} data-tip="Planifier les exécutions de la mission" onClick={handleSchedule}>
                {recurrence ?? 'une fois'}
              </button>
              {info.doneAtUtc && <span className="shrink-0 rounded-full bg-tily-green-soft px-[8px] py-[1px] text-[11px] text-tily-green-deep">terminée</span>}
              <span className="flex-1" />
              {running ? (
                <button type="button" className={ACTION} data-tip="Arrêter le chef et les agents ; la mission se reprend avec leurs conversations" onClick={handleStop}>
                  Arrêter
                </button>
              ) : (
                <>
                  <button type="button" className={PRIMARY} data-tip="Relancer le chef et les agents avec leur conversation" onClick={handleResume}>
                    Reprendre
                  </button>
                  <button type="button" className={ACTION} data-tip="Repartir d’un chef neuf, avec les résultats précédents ; les agents d’avant sont fermés, leurs dossiers restent" onClick={handleRunAgain}>
                    Nouvelle exécution
                  </button>
                </>
              )}
              <button type="button" className={ACTION} data-tip="journal.md, tenu par Tily" onClick={handleJournal}>
                Journal
              </button>
              <button type="button" className={ACTION} data-tip={info.folder} onClick={handleReveal}>
                Ouvrir le dossier
              </button>
              <button type="button" className={PRIMARY} data-tip="Envoyer un message au chef d’orchestre, même pendant qu’il travaille" onClick={handleMessage}>
                Message au chef…
              </button>
              <button type="button" className={ACTION} data-tip="Fermer la mission dans Tily ; son dossier reste" onClick={handleClose}>
                Fermer…
              </button>
            </header>
            {scheduling && <MissionScheduleEditor key={current.id} missionId={current.id} mission={info} onClose={handleScheduleClosed} />}
            {info.summary && (
              <p data-mission-summary="" className="max-h-[96px] shrink-0 overflow-y-auto border-b border-tily-line bg-tily-green-soft/40 px-3 py-2 text-[12px] whitespace-pre-wrap text-tily-ink">
                {info.summary}
              </p>
            )}
            <div data-surface="panel" className="relative min-h-0 flex-1 bg-tily-panel p-1">
              <MissionConversations key={current.id} mission={current} renderPanes={renderPanes} />
              <LazyFilePreview />
            </div>
          </>
        ) : (
          <div className="flex flex-1 flex-col items-center justify-center gap-3 text-[13px] text-tily-muted">
            <p>Lancez une mission : un objectif, un chef d’orchestre, autant d’agents qu’il faut.</p>
            <button type="button" className={PRIMARY} onClick={openNewMission}>
              Nouvelle mission
            </button>
          </div>
        )}
      </main>
      {info && (
        <aside aria-label="Dossier de la mission" data-surface="paper" className="flex w-[280px] shrink-0 flex-col border-l border-tily-line bg-tily-paper">
          <div className="flex h-[36px] shrink-0 items-center px-3 text-[11px] font-semibold text-tily-muted uppercase">Dossier de la mission</div>
          <FileExplorer key={info.folder} root={info.folder} onOpenTerminal={onOpenTerminal} />
        </aside>
      )}
    </div>
  )
}
