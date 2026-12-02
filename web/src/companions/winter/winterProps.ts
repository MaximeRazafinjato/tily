import { BlobMood, type Blob } from '../blobModel'
import { densify, drawClayParts, puff, ring, roundedBox, star, type ClayPart, type Point } from '../cosmetics/clayShapes'

const RED = '#e0404a'
const GOLD = '#ffd84a'
const WHITE = '#ffffff'
const PAPER = '#5ab4ff'
const PAPER_STRIPE = '#a8d8ff'
const BAUBLE_SHINE = 'rgba(255, 255, 255, 0.7)'
const TREE = '#3fae5a'
const TREE_DARK = '#2c8a45'
const TRUNK = '#9a6a3a'
const SACK = '#c28a52'
const SACK_DARK = '#9a6a3a'
const CANDY = '#ffffff'
const ORNAMENTS = ['#e0404a', '#ffd84a', '#5ab4ff', '#c77dff', '#ff8a3a', '#ffffff']

const WRAP_S = 1.8
const DECORATE_S = 0.9
const RUMMAGE_S = 0.8

enum WinterAction {
  None = 'none',
  Wrap = 'wrap',
  Gaze = 'gaze',
  Decorate = 'decorate',
  Rummage = 'rummage',
}

const ACTIONS: Record<string, WinterAction> = {
  Bash: WinterAction.Wrap,
  Read: WinterAction.Gaze,
  Edit: WinterAction.Decorate,
  MultiEdit: WinterAction.Decorate,
  Write: WinterAction.Decorate,
  NotebookEdit: WinterAction.Decorate,
  Grep: WinterAction.Rummage,
  Glob: WinterAction.Rummage,
  WebSearch: WinterAction.Rummage,
  WebFetch: WinterAction.Rummage,
}

const phaseOf = (time: number, period: number): number => (((time / period) % 1) + 1) % 1

const hand = (x: number, y: number, color: string): ClayPart => ({ points: ring(x, y, 0.14, 0.14, 10), fill: color, lineScale: 0.8 })

const wrap = (time: number, color: string): ClayPart[] => {
  const phase = phaseOf(time, WRAP_S)
  const covered = Math.min(1, phase / 0.6)
  const left = -0.55
  const right = left + 1.1 * covered
  const parts: ClayPart[] = [{ points: roundedBox(-0.55, 0.42, 0.55, 1.0, 0.05), fill: SACK }]
  if (covered > 0.02) {
    parts.push({ points: roundedBox(left, 0.42, right, 1.0, 0.04), fill: PAPER })
    for (let stripe = left + 0.12; stripe < right - 0.05; stripe += 0.24) {
      parts.push({ stroke: [[stripe, 0.46], [stripe + 0.12, 0.96]], color: PAPER_STRIPE, width: 0.05, bare: true })
    }
  }
  if (phase > 0.65) {
    parts.push({ points: roundedBox(-0.08, 0.42, 0.08, 1.0, 0.02), fill: RED, lineScale: 0.5 }, { points: roundedBox(-0.55, 0.64, 0.55, 0.78, 0.02), fill: RED, lineScale: 0.5 })
  }
  if (phase > 0.8) {
    const bow = Math.min(1, (phase - 0.8) / 0.12)
    parts.push(
      { points: densify([[0, 0.42], [-0.3 * bow, 0.2], [-0.32 * bow, 0.4]]), fill: RED, lineScale: 0.6 },
      { points: densify([[0, 0.42], [0.3 * bow, 0.2], [0.32 * bow, 0.4]]), fill: RED, lineScale: 0.6 },
    )
  }
  const fold = Math.sin(time * 9) * 0.05
  parts.push(hand(right - 0.05, 0.5 + fold, color), hand(-0.62, 0.62 - fold, color))
  return parts
}

const GLASS = '#cfe8ff'

const FLAKES = [0, 1.3, 2.4, 3.6, 4.9]

const globe = (time: number, color: string): ClayPart[] => {
  const x = 0.08
  const y = 0.5
  const size = 0.42
  const parts: ClayPart[] = [
    { points: roundedBox(x - 0.34, y + size - 0.06, x + 0.34, y + size + 0.16, 0.05), fill: GOLD },
    { points: ring(x, y, size, size, 22), fill: GLASS },
    { points: densify([[x - 0.18, y + 0.26], [x, y - 0.1], [x + 0.18, y + 0.26]]), fill: TREE, lineScale: 0.6 },
    { points: ring(x, y + size * 0.72, size * 0.62, size * 0.14, 14), fill: WHITE, noLine: true },
  ]
  FLAKES.forEach((seed) => {
    const angle = time * 1.6 + seed
    parts.push({ points: ring(x + Math.cos(angle) * size * 0.6, y + Math.sin(angle * 0.7) * size * 0.55, 0.035, 0.035, 6), fill: WHITE, noLine: true })
  })
  parts.push(
    { stroke: [[x - size * 0.6, y - size * 0.35], [x - size * 0.38, y - size * 0.62]], color: BAUBLE_SHINE, width: 0.06, bare: true },
    hand(x - size - 0.04, y + 0.2 + Math.sin(time * 2) * 0.03, color),
    hand(x + size + 0.04, y + 0.2 - Math.sin(time * 2) * 0.03, color),
  )
  return parts
}

const TREE_SPOTS: Point[] = [[1.0, -0.3], [1.22, 0.16], [0.86, 0.22], [1.1, 0.58], [0.82, 0.62], [1.32, 0.66]]

const decorate = (time: number, color: string): ClayPart[] => {
  const hung = Math.floor(time / DECORATE_S) % (TREE_SPOTS.length + 2)
  const reach = phaseOf(time, DECORATE_S)
  const target = TREE_SPOTS[Math.min(hung, TREE_SPOTS.length - 1)]
  const parts: ClayPart[] = [
    { points: roundedBox(1.0, 0.78, 1.16, 1.0, 0.03), fill: TRUNK },
    { points: densify([[0.62, 0.82], [1.08, 0.18], [1.54, 0.82]]), fill: TREE_DARK },
    { points: densify([[0.72, 0.36], [1.08, -0.18], [1.44, 0.36]]), fill: TREE },
    { points: densify([[0.82, -0.08], [1.08, -0.52], [1.34, -0.08]]), fill: TREE },
    { points: star(1.08, -0.6, 0.16), fill: GOLD, lineScale: 0.6 },
  ]
  TREE_SPOTS.slice(0, Math.min(hung, TREE_SPOTS.length)).forEach(([x, y], index) => parts.push({ points: ring(x, y, 0.08, 0.08, 8), fill: ORNAMENTS[index % ORNAMENTS.length], lineScale: 0.5 }))
  if (hung < TREE_SPOTS.length) {
    const handX = 0.5 + (target[0] - 0.5) * Math.sin(reach * Math.PI)
    const handY = 0.5 + (target[1] - 0.5) * Math.sin(reach * Math.PI)
    parts.push({ points: ring(handX, handY + 0.12, 0.08, 0.08, 8), fill: ORNAMENTS[hung % ORNAMENTS.length], lineScale: 0.5 }, hand(handX, handY, color))
  } else {
    parts.push(hand(0.62, 0.6, color))
  }
  return parts
}

const candyCane = (x: number, y: number): ClayPart[] => [
  { stroke: [[x, y + 0.24], [x, y - 0.1], [x + 0.06, y - 0.2], [x + 0.16, y - 0.18], [x + 0.18, y - 0.08]], color: CANDY, width: 0.08 },
  { stroke: [[x, y + 0.14], [x, y + 0.04]], color: RED, width: 0.08, bare: true },
  { stroke: [[x, y - 0.06], [x + 0.04, y - 0.16]], color: RED, width: 0.08, bare: true },
]

const rummage = (time: number, color: string): ClayPart[] => {
  const phase = phaseOf(time, RUMMAGE_S)
  const kind = Math.floor(time / RUMMAGE_S) % 3
  const itemX = 1.0 - phase * 0.5
  const itemY = 0.1 - Math.sin(phase * Math.PI) * 0.7
  const item: ClayPart[] = kind === 0 ? [{ points: star(itemX, itemY, 0.18), fill: GOLD, lineScale: 0.6 }] : kind === 1 ? candyCane(itemX, itemY) : [{ points: ring(itemX, itemY, 0.14, 0.14, 12), fill: ORNAMENTS[2], lineScale: 0.6 }]
  return [
    ...(phase < 0.9 ? item : []),
    { points: puff(1.02, 0.66, 0.44, 0.4, 7, 0.06), fill: SACK },
    { points: ring(1.02, 0.3, 0.3, 0.1, 12), fill: SACK_DARK, lineScale: 0.6 },
    hand(0.86 + Math.sin(time * 11) * 0.06, 0.34 + Math.cos(time * 11) * 0.04, color),
  ]
}

export const drawWinterProps = (context: CanvasRenderingContext2D, blob: Blob, radius: number, color: string): void => {
  const action = blob.mood === BlobMood.Working ? (ACTIONS[blob.tool] ?? WinterAction.None) : WinterAction.None
  const parts =
    action === WinterAction.Wrap
      ? wrap(blob.clock, color)
      : action === WinterAction.Gaze
        ? globe(blob.clock, color)
        : action === WinterAction.Decorate
          ? decorate(blob.clock, color)
          : action === WinterAction.Rummage
            ? rummage(blob.clock, color)
            : []
  if (parts.length === 0) {
    return
  }
  context.save()
  drawClayParts(context, parts, blob.clock, radius)
  context.restore()
}
