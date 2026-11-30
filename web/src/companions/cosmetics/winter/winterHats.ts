import { CompanionHat } from '../cosmeticCatalog'
import { arc, densify, mirror, puff, ring, roundedBox, star, type ClayPart, type Point } from '../clayShapes'

export const WINTER_RED = '#e0404a'
export const WINTER_FUR = '#ffffff'
export const WINTER_GOLD = '#ffd84a'
export const WINTER_GREEN = '#3fae5a'
const VELVET = '#9a6a3a'
const VELVET_LIGHT = '#c28a52'
const HOLLY = '#2c8a45'
const BERRY = '#e0303a'
const ICE = 'rgba(190, 230, 255, 0.85)'
const ICE_DEEP = '#8ccfff'
const MUFF = '#ff8aa8'
const BAND = '#c9cdd8'

const sway = (time: number, speed: number, amount: number): number => Math.sin(time * speed) * amount

export const santaHatParts = (time: number): ClayPart[] => {
  const tip = sway(time, 2.6, 0.06)
  return [
    { points: densify([[-0.7, -0.78], [-0.48, -1.3], [-0.05, -1.62], [0.42, -1.66], [0.82 + tip, -1.42], [1.02 + tip, -1.06], [0.8 + tip, -1.18], [0.5, -1.32], [0.62, -0.78]]), fill: WINTER_RED },
    { points: roundedBox(-0.8, -0.96, 0.8, -0.64, 0.16), fill: WINTER_FUR },
    { points: puff(1.04 + tip, -0.98, 0.21, 0.2, 6, 0.12), fill: WINTER_FUR },
  ]
}

export const elfHatParts = (time: number): ClayPart[] => {
  const tip = sway(time, 3.4, 0.08)
  return [
    { points: densify([[-0.66, -0.8], [-0.3, -1.45], [0.1 + tip, -2.05], [0.42 + tip, -2.12], [0.3, -1.6], [0.66, -0.8]]), fill: WINTER_GREEN },
    ...[-0.5, -0.16, 0.18, 0.52].map((x, index): ClayPart => ({ points: roundedBox(x - 0.17, -0.94, x + 0.17, -0.66, 0.06), fill: index % 2 ? WINTER_FUR : WINTER_RED, lineScale: 0.6 })),
    { points: ring(0.46 + tip, -2.12, 0.13, 0.13, 10), fill: WINTER_GOLD, lineScale: 0.7 },
  ]
}

const ANTLER: Point[] = [[-0.36, -0.86], [-0.48, -1.3], [-0.78, -1.5], [-0.74, -1.62], [-0.5, -1.48], [-0.56, -1.8], [-0.44, -1.86], [-0.38, -1.5], [-0.3, -1.42], [-0.2, -1.66], [-0.1, -1.6], [-0.2, -1.3], [-0.24, -0.86]]

const antlers = (time: number): ClayPart[] => {
  const bob = sway(time, 3, 0.02)
  const left = ANTLER.map(([x, y]): Point => [x, y + bob])
  return [
    { points: left, fill: VELVET_LIGHT },
    { points: mirror(left), fill: VELVET_LIGHT },
    { points: arc(0, -0.72, 0.74, 0.3, Math.PI * 1.02, Math.PI * 1.98, 12).concat(arc(0, -0.72, 0.62, 0.2, Math.PI * 1.98, Math.PI * 1.02, 12)), fill: VELVET },
  ]
}

const earmuffs = (time: number): ClayPart[] => [
  { stroke: arc(0, -0.5, 0.86, 0.62, Math.PI * 1.05, Math.PI * 1.95, 16), color: BAND, width: 0.12 },
  ...[-1, 1].map((side): ClayPart => ({ points: puff(side * 0.9, -0.22, 0.27, 0.3, 8, 0.12 + sway(time, 4, 0.02)), fill: MUFF })),
]

const hollyCrown = (time: number): ClayPart[] => {
  const leaf = (cx: number, cy: number, angle: number, fill: string): ClayPart => {
    const points: Point[] = [[-0.24, 0], [-0.16, -0.08], [-0.08, -0.03], [0, -0.1], [0.08, -0.03], [0.16, -0.08], [0.24, 0], [0.16, 0.08], [0.08, 0.03], [0, 0.1], [-0.08, 0.03], [-0.16, 0.08]]
    return { points: points.map(([x, y]): Point => [cx + x * Math.cos(angle) - y * Math.sin(angle), cy + x * Math.sin(angle) + y * Math.cos(angle)]), fill, lineScale: 0.6, sharp: true }
  }
  const leaves = [-0.62, -0.38, -0.12, 0.14, 0.4, 0.64].map((x, index) => leaf(x, -0.86 + Math.abs(x) * 0.1, (index % 2 ? 0.5 : -0.5) + x * 0.3, index % 2 ? HOLLY : WINTER_GREEN))
  const bob = Math.sin(time * 3) * 0.015
  return [
    { points: arc(0, -0.78, 0.72, 0.18, Math.PI * 1.05, Math.PI * 1.95, 14).concat(arc(0, -0.78, 0.6, 0.1, Math.PI * 1.95, Math.PI * 1.05, 14)), fill: HOLLY },
    ...leaves,
    ...[[-0.24, -0.92], [-0.16, -0.98], [-0.3, -1.0], [0.26, -0.9], [0.34, -0.98]].map(([x, y]): ClayPart => ({ points: ring(x, y + bob, 0.07, 0.07, 8), fill: BERRY, lineScale: 0.5 })),
  ]
}

const treeStar = (time: number): ClayPart[] => {
  const tilt = Math.sin(time * 1.6) * 0.08
  const points = star(0, -1.4, 0.44, 0.5, 5).map(([x, y]): Point => [x * Math.cos(tilt) - (y + 1.4) * Math.sin(tilt), -1.4 + x * Math.sin(tilt) + (y + 1.4) * Math.cos(tilt)])
  const glints: ClayPart[] = [0, 1, 2].map((index): ClayPart => {
    const phase = (time * 0.8 + index / 3) % 1
    const angle = index * 2.1 + 0.6
    return { points: star(Math.cos(angle) * 0.62, -1.4 + Math.sin(angle) * 0.5, 0.1 * Math.sin(phase * Math.PI), 0.3), fill: '#fff8c8', noLine: true }
  })
  return [
    { points: roundedBox(-0.1, -1.02, 0.1, -0.84, 0.04), fill: '#c99a20', lineScale: 0.6 },
    { points, fill: WINTER_GOLD },
    { points: star(-0.06, -1.44, 0.16, 0.5, 5), fill: '#fff2a8', noLine: true },
    ...glints,
  ]
}

const iceCrown = (time: number): ClayPart[] => {
  const spikes = [[-0.56, 0.36], [-0.28, 0.6], [0, 0.78], [0.28, 0.58], [0.56, 0.38]]
  const glint = (time * 0.5) % 1
  return [
    ...spikes.map(([x, length]): ClayPart => ({ points: densify([[x - 0.14, -0.82], [x - 0.02, -0.82 - length], [x + 0.02, -0.82 - length], [x + 0.14, -0.82]]), fill: ICE })),
    ...spikes.map(([x, length]): ClayPart => ({ stroke: [[x - 0.05, -0.86], [x - 0.02, -0.82 - length * 0.7]], color: '#ffffff', width: 0.04, bare: true })),
    { points: roundedBox(-0.74, -0.92, 0.74, -0.7, 0.1), fill: ICE_DEEP },
    { points: puff(-0.4, -0.94, 0.2, 0.06, 4, 0.2), fill: '#ffffff', lineScale: 0.5 },
    { points: puff(0.36, -0.94, 0.16, 0.05, 4, 0.2), fill: '#ffffff', lineScale: 0.5 },
    { points: star(-0.56 + glint * 1.12, -1.1, 0.08 * Math.sin(glint * Math.PI), 0.3), fill: '#ffffff', noLine: true },
  ]
}

export const WINTER_HATS: Partial<Record<CompanionHat, (time: number) => ClayPart[]>> = {
  [CompanionHat.SantaHat]: santaHatParts,
  [CompanionHat.ElfHat]: elfHatParts,
  [CompanionHat.ReindeerAntlers]: antlers,
  [CompanionHat.Earmuffs]: earmuffs,
  [CompanionHat.HollyCrown]: hollyCrown,
  [CompanionHat.TreeStar]: treeStar,
  [CompanionHat.IceCrown]: iceCrown,
}
