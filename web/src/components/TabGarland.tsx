import type { CSSProperties } from 'react'
import { useShallow } from 'zustand/react/shallow'
import { STATE_LABELS } from '../agents/agentSummary'
import { AgentState } from '../bridge/messages'
import { joinPane } from '../terminal/terminalActions'
import { useAgentStore } from '../store/agentStore'
import { useSeasonStore } from '../store/seasonStore'

const STATE_COLORS: Record<AgentState, string> = {
  [AgentState.Working]: 'var(--color-tily-status-working)',
  [AgentState.Waiting]: 'var(--color-tily-status-waiting)',
  [AgentState.Done]: 'var(--color-tily-status-done)',
  [AgentState.Error]: 'var(--color-tily-status-error)',
  [AgentState.Unknown]: 'var(--color-tily-status-unknown)',
}
const DECOR_COLORS = ['#ff5a5a', '#ffd84a', '#5ab4ff', '#c77dff']
const SLOTS = 22
const SAG = 7

const yAt = (share: number): number => 3 + Math.sin(share * Math.PI * 6) ** 2 * SAG

export function TabGarland() {
  const active = useSeasonStore((store) => store.season?.active ?? false)
  const agents = useAgentStore(useShallow((store) => Object.values(store.agents).map((agent) => `${agent.paneId}|${agent.state}`)))
  if (!active) {
    return null
  }
  const wire = Array.from({ length: 61 }, (_, index) => `${(index / 60) * 100},${yAt(index / 60)}`).join(' ')
  const agentSlots = agents.map((_, index) => Math.round(((index + 0.5) / Math.max(agents.length, 1)) * (SLOTS - 1)))
  return (
    <div className="pointer-events-none absolute inset-x-0 top-0 h-[16px]">
      <svg className="absolute inset-0 size-full overflow-visible" viewBox="0 0 100 16" preserveAspectRatio="none" aria-hidden="true">
        <polyline points={wire} fill="none" stroke="#1a1530" strokeWidth="1.6" vectorEffect="non-scaling-stroke" />
      </svg>
      {Array.from({ length: SLOTS }, (_, slot) => {
        const share = slot / (SLOTS - 1)
        const agentIndex = agentSlots.indexOf(slot)
        const style = { left: `${share * 100}%`, top: `${yAt(share) - 1}px` }
        if (agentIndex < 0) {
          return <span key={slot} aria-hidden="true" className="tily-garland-bulb tily-garland-decor" style={{ ...style, '--tily-bulb': DECOR_COLORS[slot % DECOR_COLORS.length], '--tily-bulb-delay': `${(slot % 5) * 0.4}s` } as CSSProperties} />
        }
        const [paneId, state] = agents[agentIndex].split('|') as [string, AgentState]
        const handleJoin = () => joinPane(paneId)
        return (
          <button
            key={slot}
            type="button"
            className="tily-garland-bulb tily-garland-agent pointer-events-auto cursor-pointer"
            data-state={state}
            style={{ ...style, '--tily-bulb': STATE_COLORS[state] } as CSSProperties}
            aria-label={`Rejoindre l’agent ${STATE_LABELS[state].toLowerCase()}`}
            data-tip={STATE_LABELS[state]}
            onClick={handleJoin}
          />
        )
      })}
    </div>
  )
}
