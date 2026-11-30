interface AdventDoorArtProps {
  day: number
  color: string
  panel: string
  shape: number
}

const INK = '#1a1530'
const SNOW = '#fbfaf6'
const SNOW_SHADE = '#c9d6ea'
const GOLD = '#ffd84a'

const BODIES = [
  'M10 116 V52 C10 26 28 12 50 12 C72 12 90 26 90 52 V116 Z',
  'M10 116 V24 C10 17 14 14 20 14 H80 C86 14 90 17 90 24 V116 Z',
  'M10 116 V38 C10 22 20 14 34 14 H66 C80 14 90 22 90 38 V116 Z',
]

const PANELS = [
  'M22 104 V56 C22 38 34 28 50 28 C66 28 78 38 78 56 V104 Z',
  'M22 104 V32 H78 V104 Z',
  'M22 104 V42 C22 34 28 30 36 30 H64 C72 30 78 34 78 42 V104 Z',
]

const CAP_TOP = [6, 8, 8]

const capPath = (top: number): string =>
  `M4 ${top + 10} C2 ${top} 12 ${top - 6} 24 ${top - 3} C32 ${top - 11} 48 ${top - 12} 56 ${top - 4} C66 ${top - 10} 84 ${top - 8} 94 ${top} C100 ${top + 6} 98 ${top + 13} 90 ${top + 13} C86 ${top + 13} 85 ${top + 22} 80 ${top + 22} C75 ${top + 22} 75 ${top + 13} 69 ${top + 13} L33 ${top + 13} C30 ${top + 13} 30 ${top + 26} 24 ${top + 26} C18 ${top + 26} 19 ${top + 13} 13 ${top + 13} C7 ${top + 13} 4 ${top + 13} 4 ${top + 10} Z`

export function AdventDoorArt({ day, color, panel, shape }: AdventDoorArtProps) {
  const top = CAP_TOP[shape]
  return (
    <svg className="size-full overflow-visible" viewBox="0 0 100 120" preserveAspectRatio="xMidYMax meet" aria-hidden="true">
      <path d={BODIES[shape]} fill={color} stroke={INK} strokeWidth="5" strokeLinejoin="round" />
      <path d={PANELS[shape]} fill={panel} stroke={INK} strokeWidth="2.5" strokeLinejoin="round" opacity="0.9" />
      {day === 24 && <path d="M50 22 V110" stroke={INK} strokeWidth="4" strokeLinecap="round" />}
      <circle cx={day === 24 ? 58 : 80} cy="96" r="4.5" fill={GOLD} stroke={INK} strokeWidth="2.5" />
      {day === 24 && <circle cx="42" cy="96" r="4.5" fill={GOLD} stroke={INK} strokeWidth="2.5" />}
      <text x="50" y="76" textAnchor="middle" className="tily-advent-number">
        {day}
      </text>
      <path d={capPath(top + 3)} fill={SNOW_SHADE} />
      <path d={capPath(top)} fill={SNOW} stroke={INK} strokeWidth="3.5" strokeLinejoin="round" />
      <circle cx="30" cy={top + 2} r="3" fill="#ffffff" />
    </svg>
  )
}
