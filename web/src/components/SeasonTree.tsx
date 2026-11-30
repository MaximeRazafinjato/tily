import { useShallow } from 'zustand/react/shallow'
import { AgentState } from '../bridge/messages'
import { useAgentStore } from '../store/agentStore'
import { useSeasonStore } from '../store/seasonStore'

const STATE_COLORS: Record<AgentState, string> = {
  [AgentState.Working]: 'var(--color-tily-status-working)',
  [AgentState.Waiting]: 'var(--color-tily-status-waiting)',
  [AgentState.Done]: 'var(--color-tily-status-done)',
  [AgentState.Error]: 'var(--color-tily-status-error)',
  [AgentState.Unknown]: 'var(--color-tily-status-unknown)',
}
const SPOTS: [number, number][] = [[24, 30], [36, 44], [17, 50], [30, 58], [42, 62], [12, 64], [24, 40], [33, 33], [20, 58], [38, 52]]
const INK = '#1a1530'

export function SeasonTree() {
  const active = useSeasonStore((store) => store.season?.active ?? false)
  const states = useAgentStore(useShallow((store) => Object.values(store.agents).map((agent) => agent.state)))
  if (!active) {
    return null
  }
  const lit = states.length > 0 && states.every((state) => state !== AgentState.Working && state !== AgentState.Waiting)
  return (
    <div className="pointer-events-none relative h-0" aria-hidden="true">
      <svg className="tily-season-tree absolute right-[10px] bottom-[6px] h-[64px] w-[52px] overflow-visible" viewBox="0 0 52 78" data-lit={lit || undefined}>
        <rect x="21" y="66" width="10" height="8" rx="2" fill="#7a4a2a" stroke={INK} strokeWidth="2" />
        <path d="M13 72h26l-3 6H16z" fill="#c0453a" stroke={INK} strokeWidth="2" strokeLinejoin="round" />
        <path d="M4 66 Q26 58 48 66 L26 38 Z" fill="#24683a" stroke={INK} strokeWidth="2.2" strokeLinejoin="round" />
        <path d="M8 50 Q26 43 44 50 L26 22 Z" fill="#2c7a45" stroke={INK} strokeWidth="2.2" strokeLinejoin="round" />
        <path d="M12 34 Q26 28 40 34 L26 10 Z" fill="#3fae5a" stroke={INK} strokeWidth="2.2" strokeLinejoin="round" />
        <path d="M6 64 Q15 60 22 62 Q30 59 38 62 Q44 60 47 64" fill="none" stroke="#ffffff" strokeWidth="2.4" strokeLinecap="round" />
        <path d="M11 48 Q19 45 26 47 Q33 44 41 47" fill="none" stroke="#ffffff" strokeWidth="2.2" strokeLinecap="round" />
        <path d="M15 32 Q21 29 26 31 Q32 28 37 31" fill="none" stroke="#ffffff" strokeWidth="2" strokeLinecap="round" />
        {states.slice(0, SPOTS.length).map((state, index) => (
          <circle key={index} className="tily-tree-ornament" cx={SPOTS[index][0]} cy={SPOTS[index][1]} r="3.6" fill={STATE_COLORS[state]} stroke={INK} strokeWidth="1.6" style={{ animationDelay: `${index * 0.3}s` }} />
        ))}
        <path className="tily-tree-star" d="M26 0 L29 7 L36 7.5 L30.5 12 L32.5 19 L26 15 L19.5 19 L21.5 12 L16 7.5 L23 7 Z" stroke={INK} strokeWidth="1.8" strokeLinejoin="round" />
      </svg>
    </div>
  )
}
