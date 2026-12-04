export const INK = '#1a1530'
export const TAU = Math.PI * 2

export type Point = [number, number]

export interface ClayPart {
  points?: Point[]
  fill?: string
  stroke?: Point[]
  color?: string
  width?: number
  closed?: boolean
  bare?: boolean
  sharp?: boolean
  noLine?: boolean
  alpha?: number
  lineScale?: number
  eyes?: boolean
}

const WOBBLE = 0.028

export const clayLine = (radius: number): number => Math.max(2.2, radius * 0.085)

export const arc = (cx: number, cy: number, rx: number, ry: number, from: number, to: number, steps: number): Point[] =>
  Array.from({ length: steps + 1 }, (_, index) => {
    const angle = from + ((to - from) * index) / steps
    return [cx + Math.cos(angle) * rx, cy + Math.sin(angle) * ry]
  })

const MAX_UNIT_TABLES = 256
const unitTables = new Map<string, Float64Array>()

const unitTable = (key: string, count: number, at: (index: number) => [number, number]): Float64Array => {
  const cached = unitTables.get(key)
  if (cached) {
    return cached
  }
  if (unitTables.size >= MAX_UNIT_TABLES) {
    unitTables.clear()
  }
  const table = new Float64Array(count * 2)
  for (let index = 0; index < count; index++) {
    const [x, y] = at(index)
    table[index * 2] = x
    table[index * 2 + 1] = y
  }
  unitTables.set(key, table)
  return table
}

const fromTable = (table: Float64Array, cx: number, cy: number, sx: number, sy: number): Point[] => {
  const points: Point[] = new Array(table.length / 2)
  for (let index = 0; index < points.length; index++) {
    points[index] = [cx + table[index * 2] * sx, cy + table[index * 2 + 1] * sy]
  }
  return points
}

export const ring = (cx: number, cy: number, rx: number, ry: number, steps = 18): Point[] =>
  fromTable(unitTable(`ring|${steps}`, steps, (index) => [Math.cos((TAU * index) / steps), Math.sin((TAU * index) / steps)]), cx, cy, rx, ry)

export const star = (cx: number, cy: number, size: number, inner = 0.42, tips = 4): Point[] =>
  fromTable(
    unitTable(`star|${tips}|${inner}`, tips * 2, (index) => {
      const angle = (index * Math.PI) / tips - Math.PI / 2
      const distance = index % 2 ? inner : 1
      return [Math.cos(angle) * distance, Math.sin(angle) * distance]
    }),
    cx,
    cy,
    size,
    size,
  )

export const roundedBox = (x0: number, y0: number, x1: number, y1: number, corner = 0.06): Point[] => [
  [x0 + corner, y0],
  [x1 - corner, y0],
  [x1, y0 + corner],
  [x1, y1 - corner],
  [x1 - corner, y1],
  [x0 + corner, y1],
  [x0, y1 - corner],
  [x0, y0 + corner],
]

export const mirror = (points: Point[]): Point[] => points.map(([x, y]) => [-x, y])

export const densify = (points: Point[], steps = 2): Point[] =>
  points.flatMap((point, index) => {
    const next = points[(index + 1) % points.length]
    return Array.from({ length: steps }, (_, step): Point => [point[0] + ((next[0] - point[0]) * step) / steps, point[1] + ((next[1] - point[1]) * step) / steps])
  })

const PUFF_POINTS = 40

export const puff = (cx: number, cy: number, rx: number, ry: number, bumps: number, amount: number): Point[] =>
  fromTable(
    unitTable(`puff|${bumps}|${amount}`, PUFF_POINTS, (index) => {
      const angle = (index / PUFF_POINTS) * TAU
      const bump = Math.sin(angle) < 0 ? 1 + amount * Math.abs(Math.sin((angle * bumps) / 2)) : 1
      return [Math.cos(angle) * bump, Math.sin(angle) * bump]
    }),
    cx,
    cy,
    rx,
    ry,
  )

export const HEART: Point[] = [[0, 0.95], [-0.95, 0.05], [-0.95, -0.5], [-0.5, -0.9], [0, -0.5], [0.5, -0.9], [0.95, -0.5], [0.95, 0.05]]

export const tracePath = (context: CanvasRenderingContext2D, points: Point[], smooth: boolean, closed: boolean): void => {
  context.beginPath()
  if (smooth && points.length > 2 && closed) {
    const last = points[points.length - 1]
    context.moveTo((last[0] + points[0][0]) / 2, (last[1] + points[0][1]) / 2)
    for (let index = 0; index < points.length; index++) {
      const point = points[index]
      const next = points[(index + 1) % points.length]
      context.quadraticCurveTo(point[0], point[1], (point[0] + next[0]) / 2, (point[1] + next[1]) / 2)
    }
    context.closePath()
    return
  }
  if (smooth && points.length > 2) {
    context.moveTo(points[0][0], points[0][1])
    for (let index = 1; index < points.length - 1; index++) {
      const point = points[index]
      const next = points[index + 1]
      context.quadraticCurveTo(point[0], point[1], (point[0] + next[0]) / 2, (point[1] + next[1]) / 2)
    }
    const last = points[points.length - 1]
    context.lineTo(last[0], last[1])
    return
  }
  points.forEach(([x, y], index) => (index ? context.lineTo(x, y) : context.moveTo(x, y)))
  if (closed) {
    context.closePath()
  }
}

const WOBBLE_X_STEP = 1.7
const WOBBLE_Y_STEP = 1.3
let wobbleSteps = new Float64Array(0)

const ensureWobbleSteps = (count: number): Float64Array => {
  if (wobbleSteps.length < count * 4) {
    const size = Math.max(count, 64)
    wobbleSteps = new Float64Array(size * 4)
    for (let index = 0; index < size; index++) {
      wobbleSteps[index * 4] = Math.sin(index * WOBBLE_X_STEP)
      wobbleSteps[index * 4 + 1] = Math.cos(index * WOBBLE_X_STEP)
      wobbleSteps[index * 4 + 2] = Math.sin(index * WOBBLE_Y_STEP)
      wobbleSteps[index * 4 + 3] = Math.cos(index * WOBBLE_Y_STEP)
    }
  }
  return wobbleSteps
}

const wobbled = (part: ClayPart, points: Point[], time: number, radius: number, seed: number): Point[] => {
  const result: Point[] = new Array(points.length)
  if (part.sharp) {
    for (let index = 0; index < points.length; index++) {
      result[index] = [points[index][0] * radius, points[index][1] * radius]
    }
    return result
  }
  const steps = ensureWobbleSteps(points.length)
  const sinX = Math.sin(time * 3 + seed)
  const cosX = Math.cos(time * 3 + seed)
  const sinY = Math.sin(time * 2.6 + seed)
  const cosY = Math.cos(time * 2.6 + seed)
  for (let index = 0; index < points.length; index++) {
    const offset = index * 4
    const wobbleX = sinX * steps[offset + 1] + cosX * steps[offset]
    const wobbleY = cosY * steps[offset + 3] - sinY * steps[offset + 2]
    result[index] = [(points[index][0] + wobbleX * WOBBLE) * radius, (points[index][1] + wobbleY * WOBBLE) * radius]
  }
  return result
}

export const drawClayParts = (context: CanvasRenderingContext2D, parts: ClayPart[], time: number, radius: number, drawEyes?: () => void): void => {
  const line = clayLine(radius)
  context.lineJoin = 'round'
  context.lineCap = 'round'
  parts.forEach((part, seed) => {
    if (part.eyes) {
      drawEyes?.()
      return
    }
    const source = part.points ?? part.stroke ?? []
    const points = wobbled(part, source, time, radius, seed)
    context.save()
    context.globalAlpha *= part.alpha ?? 1
    if (part.points) {
      tracePath(context, points, !part.sharp, true)
      context.fillStyle = part.fill ?? INK
      context.fill()
      if (!part.noLine) {
        context.strokeStyle = INK
        context.lineWidth = line * (part.lineScale ?? 1)
        context.stroke()
      }
    } else {
      const width = (part.width ?? 0.05) * radius
      if (!part.bare) {
        context.strokeStyle = INK
        context.lineWidth = width + line * 2 * (part.lineScale ?? 1)
        tracePath(context, points, true, Boolean(part.closed))
        context.stroke()
      }
      context.strokeStyle = part.color ?? INK
      context.lineWidth = width
      tracePath(context, points, true, Boolean(part.closed))
      context.stroke()
    }
    context.restore()
  })
}

export const drawClayShape = (context: CanvasRenderingContext2D, points: Point[], x: number, y: number, size: number, rotation: number, fill: string, alpha: number, line: number): void => {
  if (size <= 0.2 || alpha <= 0) {
    return
  }
  context.save()
  context.translate(x, y)
  context.rotate(rotation)
  context.globalAlpha *= Math.min(1, alpha)
  tracePath(
    context,
    points.map(([px, py]) => [px * size, py * size]),
    true,
    true,
  )
  context.fillStyle = fill
  context.fill()
  if (line > 0) {
    context.strokeStyle = INK
    context.lineWidth = line
    context.lineJoin = 'round'
    context.stroke()
  }
  context.restore()
}

export const hashUnit = (a: number, b: number, c: number): number => {
  const value = Math.sin(a * 12.9898 + b * 78.233 + c * 37.719) * 43758.5453
  return value - Math.floor(value)
}

export const smoothstep = (progress: number): number => progress * progress * (3 - 2 * progress)

export const easeInOutCubic = (progress: number): number => (progress < 0.5 ? 4 * progress ** 3 : 1 - (-2 * progress + 2) ** 3 / 2)
