import { useState, type ReactNode } from 'react'
import { openMissionAgentInTerminal, resumeMissionAgent } from '../atelier/missionLifecycle'
import { AgentState } from '../bridge/messages'
import { missionPanes } from '../model/missions'
import { folderName, type Workspace } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { AgentStateIcon } from './AgentStateIcon'
import { ChatConversation } from './ChatConversation'

interface MissionConversationsProps {
  mission: Workspace
  renderPanes: (mission: Workspace) => ReactNode
}

const CHIEF_LABEL = 'Chef d’orchestre'
const TAB = 'flex shrink-0 cursor-pointer items-center gap-[6px] rounded-md px-[8px] py-[3px] text-[12px]'

export function MissionConversations({ mission, renderPanes }: MissionConversationsProps) {
  const agents = useAgentStore((state) => state.agents)
  const [chosen, setChosen] = useState<string | null>(null)
  const [terminals, setTerminals] = useState(false)
  const panes = missionPanes(mission)
  const selected = panes.find((pane) => pane.id === chosen) ?? panes[0]
  const handleTerminals = () => setTerminals((open) => !open)
  const handleResume = () => selected && resumeMissionAgent(mission.id, selected)
  const handleTerminal = () => {
    if (selected && openMissionAgentInTerminal(mission.id, selected)) {
      setTerminals(true)
    }
  }

  return (
    <div data-mission-conversations="" className="flex h-full min-h-0 flex-col gap-1">
      <div role="tablist" aria-label="Agents de la mission" className="flex shrink-0 items-center gap-1 overflow-x-auto">
        {panes.map((pane, index) => (
          <button
            key={pane.id}
            type="button"
            role="tab"
            aria-selected={!terminals && pane.id === selected?.id}
            data-mission-agent={pane.label ?? folderName(pane.path)}
            className={`${TAB} ${!terminals && pane.id === selected?.id ? 'bg-tily-green-soft text-tily-ink' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`}
            onClick={() => {
              setChosen(pane.id)
              setTerminals(false)
            }}
          >
            <AgentStateIcon state={agents[pane.id]?.state ?? AgentState.Unknown} />
            <span className="max-w-[160px] truncate">{index === 0 ? CHIEF_LABEL : (pane.label ?? folderName(pane.path))}</span>
          </button>
        ))}
        <span aria-hidden="true" className="mx-1 h-[14px] w-px shrink-0 bg-tily-line" />
        <button
          type="button"
          role="tab"
          aria-selected={terminals}
          data-mission-terminals=""
          className={`${TAB} ${terminals ? 'bg-tily-green-soft text-tily-ink' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`}
          data-tip="Les terminaux de la mission, en second plan"
          onClick={handleTerminals}
        >
          Terminaux
        </button>
      </div>
      <div className="relative min-h-0 flex-1">
        {terminals || !selected ? (
          renderPanes(mission)
        ) : (
          <div className="flex h-full min-h-0 flex-col rounded bg-tily-paper p-2">
            <ChatConversation
              key={selected.id}
              pane={selected.id}
              title={selected.id === panes[0]?.id ? CHIEF_LABEL : (selected.label ?? folderName(selected.path))}
              savedSession={selected.claudeSession}
              fill
              onResume={handleResume}
              onTerminal={handleTerminal}
            />
          </div>
        )}
      </div>
    </div>
  )
}
