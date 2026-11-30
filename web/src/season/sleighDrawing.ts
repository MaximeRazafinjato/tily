import { densify, drawClayParts, puff, ring, roundedBox, star, type ClayPart } from '../companions/cosmetics/clayShapes'

const RED = '#e0404a'
const DARK_RED = '#a82a34'
const GOLD = '#ffd84a'
const FUR = '#ffffff'
const SKIN = '#ffc9a0'
const DEER = '#a06a3a'
const DEER_LIGHT = '#d8a878'
const ANTLER = '#e0c28a'
const NOSE = '#ff3040'
const SACK = '#c28a52'
const REIN = '#7a4a2a'
const GIFTS = ['#5ab4ff', '#3fae5a', '#c77dff', '#ff8a3a']

const reindeer = (x: number, time: number, lead: boolean): ClayPart[] => {
  const gallop = Math.sin(time * 12 + x)
  return [
    { stroke: [[x - 0.35, 0.3], [x - 0.55 - gallop * 0.2, 0.72]], color: DEER, width: 0.12 },
    { stroke: [[x + 0.35, 0.3], [x + 0.6 + gallop * 0.2, 0.62]], color: DEER, width: 0.12 },
    { points: puff(x, 0.12 + gallop * 0.04, 0.6, 0.3, 6, 0.04), fill: DEER },
    { points: puff(x - 0.05, 0.22, 0.3, 0.12, 4, 0.1), fill: DEER_LIGHT, noLine: true },
    { stroke: [[x - 0.58, 0.02], [x - 0.8, -0.12 + gallop * 0.06]], color: DEER, width: 0.08 },
    { points: ring(x + 0.62, -0.22 + gallop * 0.03, 0.26, 0.22, 12), fill: DEER },
    { stroke: [[x + 0.52, -0.4], [x + 0.42, -0.78], [x + 0.28, -0.9]], color: ANTLER, width: 0.07 },
    { stroke: [[x + 0.46, -0.62], [x + 0.62, -0.74]], color: ANTLER, width: 0.06 },
    { stroke: [[x + 0.66, -0.42], [x + 0.76, -0.8], [x + 0.92, -0.88]], color: ANTLER, width: 0.07 },
    { points: ring(x + 0.62, -0.28, 0.04, 0.05, 6), fill: '#1a1530', noLine: true },
    { points: ring(x + 0.88, -0.18, lead ? 0.1 : 0.07, lead ? 0.1 : 0.07, 8), fill: lead ? NOSE : '#3a2a20', lineScale: 0.5 },
  ]
}

const santa = (time: number): ClayPart[] => {
  const wave = Math.sin(time * 6) * 0.12
  return [
    { points: puff(-0.2, -0.75, 0.55, 0.62, 8, 0.04), fill: RED },
    { stroke: [[0.2, -0.95], [0.55, -1.35 + wave]], color: RED, width: 0.18 },
    { points: ring(0.58, -1.4 + wave, 0.12, 0.12, 8), fill: FUR, lineScale: 0.6 },
    { points: ring(-0.05, -1.45, 0.36, 0.34, 14), fill: SKIN },
    { points: puff(-0.02, -1.18, 0.34, 0.24, 7, 0.12), fill: FUR },
    { points: ring(0.12, -1.5, 0.04, 0.05, 6), fill: '#1a1530', noLine: true },
    { points: ring(0.2, -1.4, 0.07, 0.06, 8), fill: '#ff9a8a', lineScale: 0.4 },
    { points: densify([[-0.42, -1.6], [-0.1, -2.15], [0.3, -2.0], [0.36, -1.62]]), fill: RED },
    { points: roundedBox(-0.46, -1.72, 0.4, -1.56, 0.08), fill: FUR },
    { points: puff(0.32, -2.04, 0.11, 0.11, 5, 0.12), fill: FUR },
  ]
}

const sleighBody = (time: number): ClayPart[] => [
  { points: puff(-1.05, -0.55, 0.5, 0.55, 7, 0.05), fill: SACK },
  ...GIFTS.map((color, index): ClayPart => ({ points: roundedBox(-1.35 + index * 0.18, -1.2 - (index % 2) * 0.12, -1.1 + index * 0.18, -0.92 - (index % 2) * 0.12, 0.03), fill: color, lineScale: 0.5 })),
  { points: star(-1.0, -1.32 + Math.sin(time * 3) * 0.03, 0.12), fill: GOLD, lineScale: 0.4 },
  { points: [[-1.6, -0.62], [-1.4, 0.15], [0.7, 0.15], [0.95, -0.4], [0.62, -0.3], [-1.2, -0.3], [-1.35, -0.7]], fill: RED },
  { stroke: [[-1.25, -0.08], [0.6, -0.08]], color: GOLD, width: 0.07, bare: true },
  { stroke: [[-1.7, 0.42], [0.95, 0.42], [1.25, 0.12]], color: GOLD, width: 0.1 },
  { stroke: [[-1.0, 0.16], [-1.05, 0.4]], color: GOLD, width: 0.06 },
  { stroke: [[0.3, 0.16], [0.35, 0.4]], color: GOLD, width: 0.06 },
  { stroke: [[-1.6, -0.62], [-1.75, -0.85]], color: DARK_RED, width: 0.08 },
]

export const SLEIGH_WIDTH = 7.4

export const drawSleigh = (context: CanvasRenderingContext2D, x: number, y: number, size: number, time: number): void => {
  context.save()
  context.translate(x, y)
  const deer = [1.6, 3.2, 4.8]
  context.strokeStyle = REIN
  context.lineWidth = Math.max(1, size * 0.05)
  context.beginPath()
  context.moveTo(size * 0.6, -size * 0.6)
  deer.forEach((position) => context.lineTo(size * (position + 0.8), -size * 0.3))
  context.stroke()
  drawClayParts(context, deer.flatMap((position, index) => reindeer(position, time, index === deer.length - 1)), time, size)
  drawClayParts(context, [...santa(time), ...sleighBody(time)], time, size)
  context.restore()
}

export const giftParts = (time: number, color: string): ClayPart[] => {
  const wobble = Math.sin(time * 5) * 0.04
  return [
    { points: roundedBox(-0.8, -0.2, 0.8, 0.9, 0.08), fill: color },
    { points: roundedBox(-0.13, -0.2, 0.13, 0.9, 0.03), fill: RED, lineScale: 0.5 },
    { points: roundedBox(-0.92, -0.5 + wobble, 0.92, -0.16 + wobble, 0.08), fill: color },
    { points: roundedBox(-0.13, -0.5 + wobble, 0.13, -0.16 + wobble, 0.03), fill: RED, lineScale: 0.5 },
    { points: densify([[0, -0.5 + wobble], [-0.55, -1.0 + wobble], [-0.6, -0.55 + wobble]]), fill: RED },
    { points: densify([[0, -0.5 + wobble], [0.55, -1.0 + wobble], [0.6, -0.55 + wobble]]), fill: RED },
    { points: ring(0, -0.55 + wobble, 0.16, 0.13, 10), fill: RED },
  ]
}
