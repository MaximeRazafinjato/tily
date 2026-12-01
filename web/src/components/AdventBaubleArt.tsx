interface AdventBaubleArtProps {
  day: number
  color: string
}

const INK = '#1a1530'
const GOLD = '#ffd84a'

export function AdventBaubleArt({ day, color }: AdventBaubleArtProps) {
  return (
    <svg className="size-full overflow-visible" viewBox="0 0 100 100" aria-hidden="true">
      <rect x="40" y="0" width="20" height="14" rx="3" fill={GOLD} stroke={INK} strokeWidth="4" />
      <circle cx="50" cy="56" r="42" fill={color} stroke={INK} strokeWidth="5" />
      <ellipse cx="34" cy="38" rx="10" ry="6" fill="#ffffff" opacity="0.7" transform="rotate(-35 34 38)" />
      <text x="52" y="70" textAnchor="middle" className="tily-advent-number">
        {day}
      </text>
    </svg>
  )
}
