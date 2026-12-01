const INK = '#1a1530'
const GOLD = '#ffd84a'
const TRUNK = '#7a4a2a'
const NEEDLES = ['#3f8a60', '#2f7a4c']
const TIERS: [number, number, number][] = [
  [18, 46, 70],
  [50, 66, 110],
  [86, 86, 150],
  [124, 100, 196],
]

export function AdventTree() {
  return (
    <svg className="absolute inset-x-0 top-[2%] mx-auto h-[96%]" viewBox="0 0 200 220" aria-hidden="true">
      <rect x="88" y="190" width="24" height="26" rx="4" fill={TRUNK} stroke={INK} strokeWidth="4" />
      {TIERS.map(([top, half, bottom], index) => (
        <path key={top} d={`M100 ${top} L${100 + half} ${bottom} Q100 ${bottom + 10} ${100 - half} ${bottom} Z`} fill={NEEDLES[index % 2]} stroke={INK} strokeWidth="4" strokeLinejoin="round" />
      ))}
      <path d="M100 2 L106 14 L119 15 L109 23 L112 36 L100 29 L88 36 L91 23 L81 15 L94 14 Z" fill={GOLD} stroke={INK} strokeWidth="3.5" strokeLinejoin="round" />
    </svg>
  )
}
