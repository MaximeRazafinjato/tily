import type { CompanionOutfit } from '../../bridge/appearanceMessages'
import { glow } from '../../ambiance/paperScenes'
import { drawFigure } from '../blobFigure'
import { BlobMood, createBlob, createWorld, type Blob, type World } from '../blobModel'
import { CompanionFace, CompanionHat } from '../cosmetics/cosmeticCatalog'

const RED = '#c8453b'
const DARK_RED = '#9a3029'
const GOLD = '#e9b44c'
const REIN = '#5a3a24'
const REINDEER_HUE = 28
const SANTA_HUE = 2
const REINDEER_COUNT = 3

interface SleighCrew {
  world: World
  santa: Blob
  reindeer: Blob[]
}

const SANTA_OUTFIT: CompanionOutfit = { hat: CompanionHat.SantaHat, face: CompanionFace.WhiteBeard }
const REINDEER_OUTFIT: CompanionOutfit = { hat: CompanionHat.ReindeerAntlers, face: CompanionFace.ReindeerNose }

let crew: SleighCrew | null = null

const crewOf = (): SleighCrew => {
  if (crew) {
    return crew
  }
  const world = createWorld(20, 1, false)
  const make = (key: string, hue: number): Blob => {
    const blob = createBlob(world, key, key, hue, null)
    blob.grow = 1
    blob.mood = BlobMood.Idle
    return blob
  }
  crew = { world, santa: make('sleigh-santa', SANTA_HUE), reindeer: Array.from({ length: REINDEER_COUNT }, (_, index) => make(`sleigh-reindeer-${index}`, REINDEER_HUE + index * 4)) }
  return crew
}

const figure = (context: CanvasRenderingContext2D, world: World, blob: Blob, x: number, y: number, radius: number, outfit: CompanionOutfit, time: number, lift: number, look: number): void => {
  blob.clock = time
  blob.lookX = look
  blob.lookY = 0
  blob.blink = 1
  blob.outfit = outfit
  const pose = { dx: 0, dy: -lift, sx: 1, sy: 1, rotation: 0, time, hue: blob.hue }
  context.save()
  context.translate(x, y - lift)
  drawFigure(context, world, blob, radius, outfit, pose)
  context.restore()
}

export const drawBlobSleigh = (context: CanvasRenderingContext2D, x: number, y: number, size: number, time: number): void => {
  const { world, santa, reindeer } = crewOf()
  for (let index = 0; index < 6; index++) {
    const phase = (time * 1.4 + index / 6) % 1
    glow(context, x - size * (1.6 + phase * 3), y + size * (0.2 + Math.sin(index * 2) * 0.3), size * 0.55 * (1 - phase), '255, 216, 120', 0.7 * (1 - phase))
  }
  const deerRadius = size * 0.62
  const positions = reindeer.map((_, index) => ({ x: x + size * (2.4 + index * 1.7), hop: Math.abs(Math.sin(time * 7 + index * 0.9)) * size * 0.35 }))
  context.strokeStyle = REIN
  context.lineWidth = Math.max(1.5, size * 0.08)
  context.beginPath()
  context.moveTo(x + size * 0.9, y - size * 0.55)
  positions.forEach((position) => context.lineTo(position.x, y - deerRadius * 0.8 - position.hop))
  context.stroke()
  reindeer.forEach((deer, index) => figure(context, world, deer, positions[index].x, y + size * 0.15, deerRadius, REINDEER_OUTFIT, time + index, positions[index].hop, 0.8))
  figure(context, world, santa, x - size * 0.1, y - size * 0.05, size * 0.78, SANTA_OUTFIT, time, Math.abs(Math.sin(time * 3)) * size * 0.06, 0.6)
  context.save()
  context.shadowColor = 'rgba(6, 10, 22, 0.45)'
  context.shadowBlur = 6
  context.shadowOffsetY = 3
  context.fillStyle = RED
  context.beginPath()
  context.moveTo(-size * 1.35 + x, y - size * 0.75)
  context.quadraticCurveTo(-size * 1.5 + x, y + size * 0.5, -size * 0.7 + x, y + size * 0.5)
  context.lineTo(size * 1.1 + x, y + size * 0.5)
  context.quadraticCurveTo(size * 1.45 + x, y - size * 0.05, size * 1.05 + x, y - size * 0.2)
  context.lineTo(-size * 0.75 + x, y - size * 0.2)
  context.closePath()
  context.fill()
  context.restore()
  context.fillStyle = DARK_RED
  context.fillRect(x - size * 0.8, y - size * 0.08, size * 1.9, size * 0.08)
  context.fillStyle = GOLD
  context.fillRect(x - size * 1.2, y + size * 0.62, size * 2.5, size * 0.1)
  context.beginPath()
  context.arc(x + size * 1.3, y + size * 0.52, size * 0.15, -Math.PI / 2, Math.PI / 2)
  context.lineWidth = size * 0.1
  context.strokeStyle = GOLD
  context.stroke()
}

export const drawReindeerBlob = (context: CanvasRenderingContext2D, x: number, y: number, radius: number, time: number, look: number): void => {
  const { world, reindeer } = crewOf()
  figure(context, world, reindeer[0], x, y, radius, REINDEER_OUTFIT, time, Math.abs(Math.sin(time * 7)) * radius * 0.4, look)
}
