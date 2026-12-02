import { clamp, type Blob, type World } from '../blobModel'
import { faceOffset } from '../blobProps'
import { clayLine } from '../cosmetics/clayShapes'

interface Knot {
  x: number
  y: number
  px: number
  py: number
}

export interface BeardRope {
  knots: Knot[]
  behind: number
  speed: number
  anchor: { x: number; y: number } | null
  face: DOMMatrix | null
  faceX: number
}

let root: { context: CanvasRenderingContext2D; inverse: DOMMatrix } | null = null

export const BEARD_CONTEXT = 500_000
const BEARD_GROUND = 900_000
const BEARD_FULL = 1_000_000
const KNOTS = 28
const GRAVITY = 2200
const AIR_DAMPING = 0.985
const GROUND_FRICTION = 0.8
const LAY_FORCE = 900
const BEND = 1.7
const ITERATIONS = 3
const CARRY = 0.9
const TURN_SPEED = 20
const REST_SPEED = 0.05
const MAX_STEP_S = 1 / 30
const CHIN = 0.5
const MOUSTACHE = 0.28
const FLOOR_SINK = 0.08
const SHADE_SHARE = 0.8
const FUR = '#ffffff'
const FUR_SHADE = '#dfe6f2'
const INK = '#1a1530'

const lengthOf = (tokens: number, radius: number): number => {
  const growth = clamp((tokens - BEARD_CONTEXT) / (BEARD_GROUND - BEARD_CONTEXT), 0, 1)
  const extra = clamp((tokens - BEARD_GROUND) / (BEARD_FULL - BEARD_GROUND), 0, 1)
  return radius * (0.95 + growth * 4.9 + extra * 1.5)
}

const widthsOf = (tokens: number, radius: number): number[] => {
  const base = radius * (0.62 + clamp((tokens - BEARD_CONTEXT) / (BEARD_FULL - BEARD_CONTEXT), 0, 1) * 0.2)
  const tip = radius * 0.18
  return Array.from({ length: KNOTS }, (_, index) => base + (tip - base) * (index / (KNOTS - 1)) ** 0.7)
}

const floorBelow = (world: World, blob: Blob): number =>
  world.perches.filter((perch) => blob.x >= perch.x1 && blob.x <= perch.x2 && perch.y >= blob.y - 1).reduce((lowest, perch) => Math.min(lowest, perch.y), world.height)

const layOut = (chinX: number, chinY: number, floor: number, length: number, behind: number): Knot[] => {
  const drop = Math.max(0, floor - chinY)
  return Array.from({ length: KNOTS }, (_, index) => {
    const along = (length * index) / (KNOTS - 1)
    const x = along <= drop ? chinX : chinX + behind * (along - drop)
    const y = along <= drop ? chinY + along : floor
    return { x, y, px: x, py: y }
  })
}

const pushApart = (from: Knot, to: Knot, target: number): void => {
  const dx = to.x - from.x
  const dy = to.y - from.y
  const distance = Math.hypot(dx, dy) || 0.0001
  if (distance >= target) {
    return
  }
  const shift = (distance - target) / distance / 2
  to.x -= dx * shift
  to.y -= dy * shift
  from.x += dx * shift
  from.y += dy * shift
}

const chain = (rope: BeardRope, segment: number, floor: number): void => {
  for (let index = 1; index < KNOTS; index++) {
    const from = rope.knots[index - 1]
    const knot = rope.knots[index]
    let dx = knot.x - from.x
    let dy = knot.y - from.y
    const distance = Math.hypot(dx, dy) || 0.0001
    dx = (dx / distance) * segment
    dy = (dy / distance) * segment
    if (from.y + dy > floor) {
      dy = floor - from.y
      dx = (Math.sign(dx) || rope.behind) * Math.sqrt(Math.max(0, segment * segment - dy * dy))
    }
    const shiftX = from.x + dx - knot.x
    const shiftY = from.y + dy - knot.y
    knot.x += shiftX
    knot.y += shiftY
    knot.px += shiftX * CARRY
    knot.py += shiftY * CARRY
  }
}

const step = (rope: BeardRope, chinX: number, chinY: number, floor: number, length: number, dt: number): void => {
  const segment = length / (KNOTS - 1)
  const [root, ...rest] = rope.knots
  root.x = root.px = chinX
  root.y = root.py = chinY
  rest.forEach((knot) => {
    const vx = (knot.x - knot.px) * AIR_DAMPING
    const vy = (knot.y - knot.py) * AIR_DAMPING
    const grounded = knot.y >= floor - 0.5
    knot.px = knot.x
    knot.py = knot.y
    knot.x += vx + (grounded ? rope.behind * LAY_FORCE * dt * dt : 0)
    knot.y += vy + GRAVITY * dt * dt
  })
  for (let iteration = 0; iteration < ITERATIONS; iteration++) {
    for (let index = 2; index < KNOTS; index++) {
      const from = rope.knots[index - 2]
      const to = rope.knots[index]
      if (from.y < floor - 0.5 || to.y < floor - 0.5) {
        pushApart(from, to, segment * BEND)
      }
    }
    chain(rope, segment, floor)
  }
  rope.speed = 0
  rest.forEach((knot) => {
    if (knot.y >= floor - 0.5) {
      knot.px = knot.x - (knot.x - knot.px) * GROUND_FRICTION
    }
    rope.speed = Math.max(rope.speed, Math.hypot(knot.x - knot.px, knot.y - knot.py))
  })
}

export const updateBeard = (world: World, blob: Blob, dt: number): void => {
  const tokens = blob.context ?? 0
  if (!world.winter || blob.parent || blob.stored || blob.exploded > 0 || tokens < BEARD_CONTEXT) {
    blob.beard = null
    return
  }
  const chinX = blob.beard?.anchor?.x ?? blob.x + faceOffset(blob, blob.radius).x
  const chinY = blob.beard?.anchor?.y ?? blob.y - blob.radius * CHIN
  const floor = floorBelow(world, blob) - blob.radius * FLOOR_SINK
  const length = lengthOf(tokens, blob.radius)
  if (!blob.beard) {
    const behind = blob.vx > 0 ? -1 : 1
    blob.beard = { knots: layOut(chinX, chinY, floor, length, behind), behind, speed: 0, anchor: null, face: null, faceX: 0 }
  }
  if (Math.abs(blob.vx) > TURN_SPEED) {
    blob.beard.behind = -Math.sign(blob.vx)
  }
  step(blob.beard, chinX, chinY, floor, length, Math.min(dt, MAX_STEP_S))
}

export const markBeardRoot = (context: CanvasRenderingContext2D): void => {
  root = { context, inverse: context.getTransform().inverse() }
}

export const anchorBeard = (context: CanvasRenderingContext2D, blob: Blob, faceX: number, radius: number): void => {
  const rope = blob.beard
  if (!rope || !root || root.context !== context) {
    return
  }
  const face = context.getTransform()
  const chin = root.inverse.multiply(face).transformPoint(new DOMPoint(faceX, radius * CHIN))
  rope.anchor = { x: chin.x, y: chin.y }
  rope.face = face
  rope.faceX = faceX
}

export const isBeardResting = (blob: Blob): boolean => !blob.beard || blob.beard.speed < REST_SPEED

const drawMoustache = (context: CanvasRenderingContext2D, rope: BeardRope, radius: number, line: number): void => {
  const chinX = rope.face ? rope.faceX : rope.knots[0].x
  const chinY = rope.face ? radius * CHIN : rope.knots[0].y
  if (rope.face) {
    context.setTransform(rope.face)
  }
  context.fillStyle = FUR_SHADE
  context.strokeStyle = INK
  context.lineWidth = line * 0.7
  ;[-1, 1].forEach((side) => {
    context.beginPath()
    context.ellipse(chinX + side * radius * 0.2, chinY - radius * MOUSTACHE, radius * 0.24, radius * 0.11, side * 0.25, 0, Math.PI * 2)
    context.fill()
    context.stroke()
  })
}

export const drawBeard = (context: CanvasRenderingContext2D, blob: Blob, time: number): void => {
  const rope = blob.beard
  if (!rope) {
    return
  }
  const { knots } = rope
  const line = clayLine(blob.radius)
  const thickness = widthsOf(blob.context ?? 0, blob.radius).map((width, index) => width * (1 + 0.1 * Math.sin(index * 1.9 + time * 2)))
  const tube = (scale: number, extra: number, color: string, last: number): void => {
    context.strokeStyle = color
    for (let index = 0; index < last; index++) {
      context.beginPath()
      context.moveTo(knots[index].x, knots[index].y)
      context.lineTo(knots[index + 1].x, knots[index + 1].y)
      context.lineWidth = ((thickness[index] + thickness[index + 1]) / 2) * scale + extra
      context.stroke()
    }
  }
  context.save()
  context.lineJoin = 'round'
  context.lineCap = 'round'
  tube(1, line * 2, INK, KNOTS - 1)
  tube(1, 0, FUR, KNOTS - 1)
  tube(0.3, 0, FUR_SHADE, Math.round(KNOTS * SHADE_SHARE))
  drawMoustache(context, rope, blob.radius, line)
  context.restore()
}
