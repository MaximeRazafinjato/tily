import { BlobMood, clamp, type Blob } from '../../blobModel'
import { drawReindeerBlob } from '../../winter/blobSleigh'
import { CompanionAnimation } from '../cosmeticCatalog'
import { drawClayParts, puff, ring, roundedBox, TAU, type ClayPart } from '../clayShapes'
import type { FigurePose } from '../cosmeticState'

export const FIRESIDE_S = 7
const SLED = '#c8453b'
const SLED_DARK = '#9a3029'
const GOLD = '#e9b44c'
const BLADE = '#e4ebf3'
const WOOD = '#9a6a3a'
const WOOD_DARK = '#6a4424'
const STONE = '#8a8494'
const FLAME_OUTER = '#e0503a'
const FLAME_MIDDLE = '#ff9a30'
const FLAME_INNER = '#ffe28a'
const SNOW = '#ffffff'
const SNOW_SHADE = '#dbe6f4'
const REIN = '#5a3a24'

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
      const glide = Math.sin(blob.clock * 2.2)
      return { ...pose, rotation: glide * 0.16 + clamp(blob.vx / 700, -0.25, 0.25), dx: glide * radius * 0.1, dy: -radius * 0.12 }
    }
    case CompanionAnimation.Sledding:
      return { ...pose, dy: -radius * 0.26, rotation: clamp(blob.vx / 1100, -0.15, 0.15) }
    case CompanionAnimation.Sleigh:
      return { ...pose, dy: -radius * 0.3, rotation: Math.sin(blob.clock * 3) * 0.03 }
    case CompanionAnimation.Fireside: {
      const phase = firesidePhase(blob)
      return phase === null ? pose : { ...pose, rotation: blob.effect.side * 0.12 * Math.min(1, phase * 6), sy: 1 - 0.05 * Math.sin(blob.clock * 3) }
    }
    case CompanionAnimation.SnowWhirl: {
      if (whirl === null) {
        return pose
      }
      const squeeze = Math.sin(whirl * Math.PI)
      return { ...pose, rotation: whirl * TAU * 3, sx: 1 - 0.75 * squeeze, sy: 1 - 0.75 * squeeze, dy: -squeeze * radius * 0.9 }
    }
    default:
      return null
  }
}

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

const blades = (time: number): ClayPart[] =>
  [-0.34, 0.34].flatMap((x, index): ClayPart[] => {
    const lift = Math.max(0, Math.sin(time * 2.2 + index * Math.PI)) * 0.06
    return [
      { stroke: [[x, 0.9 - lift], [x, 0.98 - lift]], color: BLADE, width: 0.05 },
      { stroke: [[x - 0.3, 1.02 - lift], [x + 0.26, 1.02 - lift], [x + 0.34, 0.95 - lift]], color: BLADE, width: 0.06 },
    ]
  })

const campfire = (time: number): ClayPart[] => {
  const flicker = (offset: number) => 1 + Math.sin(time * 11 + offset) * 0.1 + Math.sin(time * 17 + offset) * 0.06
  const flame = (scale: number, fill: string, offset: number): ClayPart => {
    const height = 0.95 * scale * flicker(offset)
    return { points: [[-0.42 * scale, 0.72], [-0.32 * scale, 0.72 - height * 0.55], [-0.12 * scale, 0.72 - height * 0.4], [0, 0.72 - height], [0.14 * scale, 0.72 - height * 0.45], [0.32 * scale, 0.72 - height * 0.6], [0.42 * scale, 0.72]], fill }
  }
  return [
    ...[-0.62, -0.32, 0, 0.32, 0.62].map((x, index): ClayPart => ({ points: ring(x, 0.9, 0.17, 0.1, 10), fill: index % 2 ? STONE : '#9a94a4', lineScale: 0.7 })),
    { points: roundedBox(-0.55, 0.62, 0.55, 0.78, 0.07), fill: WOOD },
    { points: roundedBox(-0.45, 0.72, 0.45, 0.86, 0.07), fill: WOOD_DARK },
    flame(1, FLAME_OUTER, 0),
    flame(0.68, FLAME_MIDDLE, 1.3),
    flame(0.38, FLAME_INNER, 2.6),
  ]
}

const warmGlow = (context: CanvasRenderingContext2D, x: number, y: number, radius: number, strength: number): void => {
  const gradient = context.createRadialGradient(x, y, 0, x, y, radius)
  gradient.addColorStop(0, `rgba(255, 170, 80, ${0.35 * strength})`)
  gradient.addColorStop(1, 'rgba(255, 170, 80, 0)')
  context.fillStyle = gradient
  context.fillRect(x - radius, y - radius, radius * 2, radius * 2)
}

const drawParts = (context: CanvasRenderingContext2D, x: number, y: number, size: number, flip: number, parts: ClayPart[], time: number): void => {
  context.save()
  context.translate(x, y)
  context.scale(flip, 1)
  drawClayParts(context, parts, time, size)
  context.restore()
}

export const drawWinterBehind = (context: CanvasRenderingContext2D, blob: Blob, animation: string | undefined, _pose: FigurePose, radius: number, whirl: number | null): void => {
  const side = sideOf(blob)
  switch (animation) {
    case CompanionAnimation.Skating: {
      context.save()
      context.strokeStyle = 'rgba(220, 235, 255, 0.55)'
      context.lineWidth = Math.max(1, radius * 0.05)
      context.lineCap = 'round'
      ;[0, 1].forEach((line) => {
        context.beginPath()
        context.moveTo(blob.x - side * radius * 0.3, blob.y + 1 + line * 3)
        context.quadraticCurveTo(blob.x - side * radius * 1.4, blob.y - 1 + line * 3, blob.x - side * radius * 2.4, blob.y + 2 + line * 3)
        context.stroke()
      })
      context.restore()
      return
    }
    case CompanionAnimation.Sleigh: {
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
      return
    }
    case CompanionAnimation.Fireside: {
      const phase = firesidePhase(blob)
      if (phase === null) {
        return
      }
      const grow = Math.min(1, phase * 8, (1 - phase) * 8)
      const fireX = blob.x + blob.effect.side * radius * 1.8
      warmGlow(context, fireX, blob.y - radius * 0.4, radius * 2.6 * grow, grow)
      drawParts(context, fireX, blob.y - radius * 0.9 * grow, radius * 0.8 * grow, 1, campfire(blob.clock), blob.clock)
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
        const parts: ClayPart[] = []
        for (let index = 0; index < 18; index++) {
          const height = index / 18
          const angle = blob.clock * 10 + index * 1.1
          const spread = 0.25 + height * 1.1
          const depth = Math.sin(angle)
          parts.push({ points: puff(Math.cos(angle) * spread, -height * 3, 0.16 + height * 0.1, 0.12 + height * 0.06, 5, 0.15), fill: depth > 0 ? SNOW : SNOW_SHADE, lineScale: 0.5, alpha: strength })
        }
        drawParts(context, x, y, radius, 1, parts, blob.clock)
      })
      return
    }
    default:
  }
}

export const drawWinterFront = (context: CanvasRenderingContext2D, blob: Blob, animation: string | undefined, pose: FigurePose, radius: number): void => {
  const side = sideOf(blob)
  const parts = animation === CompanionAnimation.Skating ? blades(blob.clock) : animation === CompanionAnimation.Sledding ? sled() : animation === CompanionAnimation.Sleigh ? sleighBody() : null
  if (!parts) {
    return
  }
  drawParts(context, blob.x + pose.dx, blob.y - radius, radius, side, parts, blob.clock)
}
