import { CompanionHat } from '../cosmeticCatalog'
import { arc, densify, mirror, puff, ring, roundedBox, star, type ClayPart, type Point } from '../clayShapes'

export const WINTER_RED = '#e0404a'
export const WINTER_FUR = '#ffffff'
export const WINTER_GOLD = '#ffd84a'
export const WINTER_GREEN = '#3fae5a'
const VELVET = '#9a6a3a'
const VELVET_LIGHT = '#c28a52'
const HOLLY = '#2c8a45'
const ICE = '#a8dcff'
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
  ...[-1, 1].map((side): ClayPart => ({ points: puff(side * 0.9, -0.22, 0.27, 0.3 + sway(time, 4, 0.02), 8, 0.12), fill: MUFF })),
]

const HAT_SCALE = 1.45

const bigger = (parts: (time: number) => ClayPart[]) => (time: number): ClayPart[] => {
  const grow = ([x, y]: Point): Point => [x * HAT_SCALE, -0.75 + (y + 0.75) * HAT_SCALE]
  return parts(time).map((part) => ({ ...part, points: part.points?.map(grow), stroke: part.stroke?.map(grow), width: part.width ? part.width * HAT_SCALE : part.width }))
}

const hollyCrown = (time: number): ClayPart[] => [
  { points: densify([[0, -0.86], [-0.3, -1.1], [-0.62, -1.02], [-0.48, -0.86], [-0.6, -0.72], [-0.28, -0.76]]), fill: WINTER_GREEN },
  { points: densify([[0, -0.86], [0.3, -1.1], [0.62, -1.02], [0.48, -0.86], [0.6, -0.72], [0.28, -0.76]]), fill: HOLLY },
  ...[[-0.1, -0.96], [0.1, -0.96], [0, -1.12]].map(([x, y]): ClayPart => ({ points: ring(x, y + Math.sin(time * 3) * 0.01, 0.12, 0.12, 10), fill: WINTER_RED })),
]

const treeStar = (time: number): ClayPart[] => {
  const bob = Math.sin(time * 5) * 0.08
  return [
    { stroke: [[0, -0.86], [-0.1, -1.0], [0.1, -1.12], [-0.1, -1.24], [0, -1.36 + bob]], color: BAND, width: 0.07 },
    { points: star(0, -1.64 + bob, 0.38, 0.5, 5), fill: WINTER_GOLD },
  ]
}

const iceCrown = (time: number): ClayPart[] => [
  { points: roundedBox(-0.46, -1.52 + Math.sin(time * 2) * 0.02, 0.46, -0.78, 0.14), fill: ICE },
  { stroke: [[-0.3, -1.38], [-0.3, -1.0]], color: WINTER_FUR, width: 0.08, bare: true },
]

export const WINTER_HATS: Partial<Record<CompanionHat, (time: number) => ClayPart[]>> = {
  [CompanionHat.SantaHat]: santaHatParts,
  [CompanionHat.ElfHat]: elfHatParts,
  [CompanionHat.ReindeerAntlers]: antlers,
  [CompanionHat.Earmuffs]: earmuffs,
  [CompanionHat.HollyCrown]: bigger(hollyCrown),
  [CompanionHat.TreeStar]: bigger(treeStar),
  [CompanionHat.IceCrown]: bigger(iceCrown),
}
