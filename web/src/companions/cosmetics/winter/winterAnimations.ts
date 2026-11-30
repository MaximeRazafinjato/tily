import { BlobMood, clamp, type Blob } from '../../blobModel'
import { CompanionAnimation } from '../cosmeticCatalog'
import { drawClayParts, drawClayShape, puff, ring, roundedBox, star, TAU, type ClayPart } from '../clayShapes'
import type { FigurePose } from '../cosmeticState'

export const FIRESIDE_S = 7
const SLED = '#c0453a'
const RUNNER = '#c9cdd8'
const WOOD = '#9a6a3a'
const WOOD_DARK = '#6a4424'
const REINDEER = '#a06a3a'
const ANTLER = '#e0c28a'
const NOSE = '#ff3040'
const BLADE = '#dfe6f0'
const BOOT = '#ffffff'
const FLAME_OUTER = '#ff7a20'
const FLAME_INNER = '#ffd84a'
const SNOW = '#ffffff'

const sideOf = (blob: Blob): number => Math.sign(blob.vx) || blob.effect.side

export const firesidePhase = (blob: Blob): number | null => {
  const phase = (blob.clock - blob.effect.startedAt) / FIRESIDE_S
  return phase >= 0 && phase < 1 && blob.mood === BlobMood.Idle ? phase : null
}

export const startFireside = (blob: Blob, random: (min: number, max: number) => number): void => {
  if (blob.mood !== BlobMood.Idle || firesidePhase(blob) !== null) {
    return
  }
  Object.assign(blob.effect, { startedAt: blob.clock, nextAt: blob.clock + random(16, 28) })
}

export const winterPose = (blob: Blob, animation: string | undefined, pose: FigurePose, radius: number, whirl: number | null): FigurePose | null => {
  switch (animation) {
    case CompanionAnimation.Skating: {
      const glide = Math.sin(blob.clock * 2.4)
      return { ...pose, rotation: glide * 0.12 + clamp(blob.vx / 900, -0.2, 0.2), dx: glide * radius * 0.08, dy: -radius * 0.16 }
    }
    case CompanionAnimation.Sledding:
      return { ...pose, dy: -radius * 0.26, rotation: clamp(blob.vx / 1100, -0.15, 0.15) }
    case CompanionAnimation.Sleigh:
      return { ...pose, dy: -radius * 0.3, rotation: Math.sin(blob.clock * 3) * 0.03 }
    case CompanionAnimation.Fireside: {
      const phase = firesidePhase(blob)
      return phase === null ? pose : { ...pose, rotation: blob.effect.side * 0.1 * Math.sin(Math.min(1, phase * 6) * Math.PI * 0.5), sy: 1 - 0.05 * Math.sin(blob.clock * 3) }
    }
    case CompanionAnimation.SnowWhirl: {
      if (whirl === null) {
        return pose
      }
      const squeeze = Math.sin(whirl * Math.PI)
      return { ...pose, rotation: whirl * TAU * 3, sx: 1 - 0.7 * squeeze, sy: 1 - 0.7 * squeeze, dy: -squeeze * radius * 0.8 }
    }
    default:
      return null
  }
}

const reindeer = (time: number): ClayPart[] => {
  const trot = Math.sin(time * 10) * 0.08
  return [
    { stroke: [[-0.25, 0.55], [-0.3, 1.0 + trot]], color: REINDEER, width: 0.12 },
    { stroke: [[0.25, 0.55], [0.3, 1.0 - trot]], color: REINDEER, width: 0.12 },
    { points: puff(0, 0.35, 0.55, 0.32, 6, 0.04), fill: REINDEER },
    { points: ring(0.58, -0.05, 0.28, 0.25, 12), fill: REINDEER },
    { stroke: [[0.5, -0.25], [0.42, -0.6], [0.3, -0.72]], color: ANTLER, width: 0.07 },
    { stroke: [[0.64, -0.25], [0.72, -0.6], [0.86, -0.7]], color: ANTLER, width: 0.07 },
    { points: ring(0.86, 0.0, 0.08, 0.08, 8), fill: NOSE, lineScale: 0.5 },
    { points: ring(0.6, -0.1, 0.04, 0.05, 6), fill: '#1a1530', noLine: true },
  ]
}

const sled = (): ClayPart[] => [
  { stroke: [[-1.0, 1.02], [0.95, 1.02], [1.15, 0.86]], color: RUNNER, width: 0.08 },
  { stroke: [[-0.6, 0.86], [-0.6, 1.0]], color: RUNNER, width: 0.06 },
  { stroke: [[0.5, 0.86], [0.5, 1.0]], color: RUNNER, width: 0.06 },
  { points: roundedBox(-1.0, 0.7, 1.0, 0.88, 0.06), fill: WOOD },
]

const sleighBody = (): ClayPart[] => [
  { stroke: [[-1.15, 1.04], [1.05, 1.04], [1.28, 0.78]], color: '#ffd84a', width: 0.08 },
  { points: [[-1.15, 0.36], [-0.95, 0.96], [0.95, 0.96], [1.1, 0.55], [0.8, 0.6], [-0.9, 0.62], [-1.0, 0.3]], fill: SLED },
  { stroke: [[-0.85, 0.78], [0.8, 0.78]], color: '#ffd84a', width: 0.05, bare: true },
]

const skates = (time: number): ClayPart[] =>
  [-0.32, 0.32].flatMap((x, index): ClayPart[] => {
    const lift = Math.max(0, Math.sin(time * 2.4 + index * Math.PI)) * 0.08
    return [
      { points: roundedBox(x - 0.22, 0.72 - lift, x + 0.18, 0.96 - lift, 0.08), fill: BOOT },
      { stroke: [[x - 0.28, 1.04 - lift], [x + 0.26, 1.04 - lift], [x + 0.32, 0.98 - lift]], color: BLADE, width: 0.06 },
    ]
  })

const campfire = (time: number): ClayPart[] => {
  const flicker = 1 + Math.sin(time * 13) * 0.1 + Math.sin(time * 21) * 0.06
  return [
    { stroke: [[-0.5, 0.95], [0.5, 0.75]], color: WOOD_DARK, width: 0.16 },
    { stroke: [[-0.5, 0.75], [0.5, 0.95]], color: WOOD, width: 0.16 },
    { points: [[-0.34, 0.8], [-0.24, 0.2 * flicker], [-0.06, 0.45], [0.04, -0.3 * flicker], [0.16, 0.38], [0.3, 0.1 * flicker], [0.36, 0.8]], fill: FLAME_OUTER, lineScale: 0.6 },
    { points: [[-0.16, 0.8], [-0.04, 0.38 * flicker], [0.06, 0.55], [0.18, 0.8]], fill: FLAME_INNER, noLine: true },
  ]
}

const drawParts = (context: CanvasRenderingContext2D, x: number, y: number, size: number, flip: number, parts: ClayPart[], time: number): void => {
  context.save()
  context.translate(x, y)
  context.scale(flip, 1)
  drawClayParts(context, parts, time, size)
  context.restore()
}

export const drawWinterBehind = (context: CanvasRenderingContext2D, blob: Blob, animation: string | undefined, pose: FigurePose, radius: number, whirl: number | null): void => {
  const side = sideOf(blob)
  const centerY = blob.y - radius
  switch (animation) {
    case CompanionAnimation.Sleigh:
      drawParts(context, blob.x + side * radius * 2.0, centerY + pose.dy * 0.3, radius * 0.7, side, reindeer(blob.clock * (Math.abs(blob.vx) > 20 ? 1 : 0.2)), blob.clock)
      context.save()
      context.strokeStyle = '#7a4a2a'
      context.lineWidth = Math.max(1.5, radius * 0.05)
      context.beginPath()
      context.moveTo(blob.x + side * radius * 0.9, centerY + radius * 0.4)
      context.lineTo(blob.x + side * radius * 1.7, centerY + radius * 0.2)
      context.stroke()
      context.restore()
      return
    case CompanionAnimation.Fireside: {
      const phase = firesidePhase(blob)
      if (phase === null) {
        return
      }
      const grow = Math.min(1, phase * 8, (1 - phase) * 8)
      drawParts(context, blob.x + blob.effect.side * radius * 1.7, blob.y - radius * grow, radius * 0.75 * grow, 1, campfire(blob.clock), blob.clock)
      return
    }
    case CompanionAnimation.SnowWhirl: {
      if (whirl === null) {
        return
      }
      const strength = Math.sin(whirl * Math.PI)
      ;[
        [blob.effect.fromX, blob.effect.fromY],
        [blob.effect.toX, blob.effect.toY],
      ].forEach(([x, y]) => {
        for (let index = 0; index < 14; index++) {
          const angle = blob.clock * 9 + (index * TAU) / 14
          const height = ((index * 0.37 + blob.clock * 1.5) % 1) * radius * 2.6
          const spread = radius * (0.3 + (height / (radius * 2.6)) * 0.9)
          drawClayShape(context, star(0, 0, 1, 0.5, 6), x + Math.cos(angle) * spread, y - height, radius * 0.09 * strength, angle, SNOW, strength, 0)
        }
      })
      return
    }
    default:
  }
}

export const drawWinterFront = (context: CanvasRenderingContext2D, blob: Blob, animation: string | undefined, pose: FigurePose, radius: number): void => {
  const side = sideOf(blob)
  const parts = animation === CompanionAnimation.Skating ? skates(blob.clock) : animation === CompanionAnimation.Sledding ? sled() : animation === CompanionAnimation.Sleigh ? sleighBody() : null
  if (!parts) {
    return
  }
  drawParts(context, blob.x + pose.dx, blob.y - radius, radius, side, parts, blob.clock)
}
