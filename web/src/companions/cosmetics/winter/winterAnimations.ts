import { clamp, type Blob } from '../../blobModel'
import { drawReindeerBlob } from '../../winter/blobSleigh'
import { CompanionAnimation } from '../cosmeticCatalog'
import { drawClayParts, puff, ring, roundedBox, TAU, type ClayPart } from '../clayShapes'
import type { FigurePose } from '../cosmeticState'

export enum MotionKind {
  Move = 'move',
  Stay = 'stay',
}

export interface MotionPeriod {
  kind: MotionKind
  duration: number
  every: [number, number]
}

export interface WinterMotion {
  period?: MotionPeriod
  pose?: (blob: Blob, pose: FigurePose, radius: number, phase: number | null) => FigurePose
  behind?: (context: CanvasRenderingContext2D, blob: Blob, pose: FigurePose, radius: number, phase: number | null) => void
  front?: (context: CanvasRenderingContext2D, blob: Blob, pose: FigurePose, radius: number, phase: number | null) => void
}

const SLED = '#c8453b'
const SLED_DARK = '#9a3029'
const GOLD = '#e9b44c'
const BLADE = '#dfe7f2'
const WOOD = '#9a6a3a'
const FLAME_MIDDLE = '#ff9a30'
const FLAME_INNER = '#ffe28a'
const SNOW = '#ffffff'
const SNOW_SHADE = '#8cc8ff'
const REIN = '#5a3a24'
const LANTERN = '#3a3a4a'

export const sideOf = (blob: Blob): number => Math.sign(blob.vx) || blob.effect.side

export const drawParts = (context: CanvasRenderingContext2D, x: number, y: number, size: number, flip: number, parts: ClayPart[], time: number): void => {
  context.save()
  context.translate(x, y)
  context.scale(flip, 1)
  drawClayParts(context, parts, time, size)
  context.restore()
}

export const warmGlow = (context: CanvasRenderingContext2D, x: number, y: number, radius: number, strength: number): void => {
  const gradient = context.createRadialGradient(x, y, 0, x, y, radius)
  gradient.addColorStop(0, `rgba(255, 170, 80, ${0.35 * strength})`)
  gradient.addColorStop(1, 'rgba(255, 170, 80, 0)')
  context.fillStyle = gradient
  context.fillRect(x - radius, y - radius, radius * 2, radius * 2)
}

export const frontParts = (parts: (blob: Blob) => ClayPart[]): WinterMotion['front'] => (context, blob, pose, radius) => drawParts(context, blob.x + pose.dx, blob.y - radius, radius, sideOf(blob), parts(blob), blob.clock)

const sled = (): ClayPart[] => [
  { stroke: [[-1.0, 1.02], [0.95, 1.02], [1.15, 0.84]], color: GOLD, width: 0.08 },
  { stroke: [[-0.6, 0.86], [-0.6, 1.0]], color: GOLD, width: 0.06 },
  { stroke: [[0.5, 0.86], [0.5, 1.0]], color: GOLD, width: 0.06 },
  { points: roundedBox(-1.0, 0.7, 1.0, 0.88, 0.06), fill: WOOD },
]

const sleighBody = (): ClayPart[] => [
  { stroke: [[-1.15, 1.04], [1.05, 1.04], [1.28, 0.78]], color: GOLD, width: 0.09 },
  { points: [[-1.2, 0.3], [-1.0, 0.96], [0.95, 0.96], [1.12, 0.56], [0.82, 0.6], [-0.92, 0.6], [-1.02, 0.26]], fill: SLED },
  { points: roundedBox(-0.9, 0.7, 0.8, 0.78, 0.03), fill: SLED_DARK, noLine: true },
]

const skates = (time: number): ClayPart[] =>
  [-0.36, 0.36].flatMap((x, index): ClayPart[] => {
    const lift = Math.max(0, Math.sin(time * 2.2 + index * Math.PI)) * 0.08
    return [
      { points: roundedBox(x - 0.26, 0.66 - lift, x + 0.26, 1.0 - lift, 0.12), fill: SNOW, lineScale: 0.6 },
      { points: roundedBox(x - 0.38, 1.02 - lift, x + 0.34, 1.18 - lift, 0.06), fill: BLADE, lineScale: 0.5 },
      { points: ring(x + 0.36, 1.02 - lift, 0.1, 0.1, 8), fill: BLADE, lineScale: 0.5 },
    ]
  })

const lantern = (time: number): ClayPart[] => [
  { points: roundedBox(-0.3, 0.1, 0.3, 0.95, 0.08), fill: LANTERN },
  { points: roundedBox(-0.22, 0.2, 0.22, 0.85, 0.05), fill: FLAME_INNER },
  { points: ring(0, 0.55, 0.1, 0.16 + Math.sin(time * 10) * 0.02, 8), fill: FLAME_MIDDLE, noLine: true },
  { stroke: [[-0.16, 0.1], [0, -0.12], [0.16, 0.1]], color: LANTERN, width: 0.07 },
]

export const growOf = (phase: number): number => Math.min(1, phase * 8, (1 - phase) * 8)

export const WINTER_MOTIONS: Record<string, WinterMotion> = {
  [CompanionAnimation.Skating]: {
    pose: (blob, pose, radius) => {
      const glide = Math.sin(blob.clock * 2.2)
      return { ...pose, rotation: glide * 0.16 + clamp(blob.vx / 700, -0.25, 0.25), dx: glide * radius * 0.1, dy: -radius * 0.36 }
    },
    front: frontParts((blob) => skates(blob.clock)),
  },
  [CompanionAnimation.Sledding]: {
    pose: (blob, pose, radius) => ({ ...pose, dy: -radius * 0.26, rotation: clamp(blob.vx / 1100, -0.15, 0.15) }),
    front: frontParts(sled),
  },
  [CompanionAnimation.Sleigh]: {
    pose: (blob, pose, radius) => ({ ...pose, dy: -radius * 0.3, rotation: Math.sin(blob.clock * 3) * 0.03 }),
    behind: (context, blob, _pose, radius) => {
      const side = sideOf(blob)
      const deerX = blob.x + side * radius * 2.3
      context.save()
      context.strokeStyle = REIN
      context.lineWidth = Math.max(1.5, radius * 0.06)
      context.beginPath()
      context.moveTo(blob.x + side * radius * 0.9, blob.y - radius * 0.7)
      context.lineTo(deerX - side * radius * 0.4, blob.y - radius * 0.55)
      context.stroke()
      context.restore()
      drawReindeerBlob(context, deerX, blob.y, radius * 0.62, blob.clock, side * 0.8)
    },
    front: frontParts(sleighBody),
  },
  [CompanionAnimation.Fireside]: {
    period: { kind: MotionKind.Stay, duration: 7, every: [10, 18] },
    pose: (blob, pose, _radius, phase) => (phase === null ? pose : { ...pose, rotation: blob.effect.side * 0.12 * Math.min(1, phase * 6), sy: 1 - 0.05 * Math.sin(blob.clock * 3) }),
    behind: (context, blob, _pose, radius, phase) => {
      if (phase === null) {
        return
      }
      const grow = growOf(phase)
      const fireX = blob.x + blob.effect.side * radius * 1.35
      warmGlow(context, fireX, blob.y - radius * 0.4, radius * 2.4 * grow, grow)
      drawParts(context, fireX, blob.y - radius * 0.6 * grow, radius * 0.6 * grow, 1, lantern(blob.clock), blob.clock)
    },
  },
  [CompanionAnimation.SnowWhirl]: {
    period: { kind: MotionKind.Move, duration: 1.8, every: [4, 7] },
    pose: (_blob, pose, _radius, phase) => {
      if (phase === null) {
        return pose
      }
      const squeeze = 1 - 0.8 * Math.sin(phase * Math.PI)
      return { ...pose, sx: squeeze, sy: squeeze }
    },
    front: (context, blob, pose, radius, phase) => {
      if (phase === null) {
        return
      }
      const size = radius * 1.05 * Math.min(1, Math.sin(phase * Math.PI) * 2.5)
      const roll = phase * TAU * 3
      drawParts(context, blob.x + pose.dx, blob.y - size, size, 1, [
        { points: puff(0, 0, 1, 0.98, 8, 0.06), fill: SNOW },
        ...[0, 1, 2].map((index): ClayPart => ({ points: ring(Math.cos(roll + index * 2.1) * 0.55, Math.sin(roll + index * 2.1) * 0.55, 0.14, 0.1, 8), fill: SNOW_SHADE, noLine: true })),
      ], blob.clock)
    },
  },
}

export const winterMotion = (animation: string | undefined): WinterMotion | undefined => (animation ? WINTER_MOTIONS[animation] : undefined)

export const periodPhase = (blob: Blob, period: MotionPeriod | undefined): number | null => {
  if (!period) {
    return null
  }
  const phase = (blob.clock - blob.effect.startedAt) / period.duration
  return phase >= 0 && phase < 1 ? phase : null
}
