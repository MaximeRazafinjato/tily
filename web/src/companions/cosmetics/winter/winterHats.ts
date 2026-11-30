import { CompanionHat } from '../cosmeticCatalog'
import { arc, densify, mirror, puff, ring, roundedBox, star, TAU, type ClayPart, type Point } from '../clayShapes'

export const WINTER_RED = '#e0404a'
export const WINTER_FUR = '#ffffff'
export const WINTER_GOLD = '#ffd84a'
export const WINTER_GREEN = '#3fae5a'
const VELVET = '#9a6a3a'
const VELVET_LIGHT = '#c28a52'
const HOLLY = '#2c8a45'
const BERRY = '#e0303a'
const CANDLE = '#fff3d6'
const FLAME = '#ffb020'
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
  const leaves: ClayPart[] = [-0.6, -0.3, 0, 0.3, 0.6].map((x, index): ClayPart => ({
    points: densify([[x - 0.26, -0.8], [x - 0.12, -0.94], [x, -0.84], [x + 0.12, -0.94], [x + 0.26, -0.8], [x + 0.12, -0.7], [x, -0.76], [x - 0.12, -0.7]]),
    fill: index % 2 ? HOLLY : WINTER_GREEN,
    lineScale: 0.7,
  }))
  const candles: ClayPart[] = [-0.42, 0, 0.42].flatMap((x, index): ClayPart[] => {
    const flicker = 1 + Math.sin(time * 15 + index * 2) * 0.12
    return [
      { points: roundedBox(x - 0.07, -1.28, x + 0.07, -0.86, 0.03), fill: CANDLE, lineScale: 0.6 },
      { points: densify([[x, -1.28 - 0.24 * flicker], [x - 0.07, -1.34], [x, -1.27], [x + 0.07, -1.34]]), fill: FLAME, lineScale: 0.4 },
    ]
  })
  const berries: ClayPart[] = [-0.45, -0.15, 0.15, 0.45].map((x): ClayPart => ({ points: ring(x, -0.82, 0.07, 0.07, 8), fill: BERRY, lineScale: 0.4 }))
  return [...candles, ...leaves, ...berries]
}

const treeStar = (time: number): ClayPart[] => {
  const spin = time * 0.6
  const rays: ClayPart[] = Array.from({ length: 8 }, (_, index): ClayPart => {
    const angle = spin + (index * TAU) / 8
    const length = 0.5 + 0.12 * Math.sin(time * 4 + index)
    return { stroke: [[Math.cos(angle) * 0.36, -1.5 + Math.sin(angle) * 0.36], [Math.cos(angle) * length, -1.5 + Math.sin(angle) * length]], color: '#fff3a0', width: 0.05, bare: true }
  })
  return [...rays, { points: star(0, -1.5, 0.38 + sway(time, 3, 0.03), 0.45, 5), fill: WINTER_GOLD }, { stroke: [[0, -1.12], [0, -0.82]], color: WINTER_GOLD, width: 0.06 }]
}

const iceCrown = (time: number): ClayPart[] => {
  const spikes: Point[] = [[-0.66, -0.72], [-0.7, -1.2], [-0.46, -0.96], [-0.24, -1.42], [0, -1.02], [0.24, -1.42], [0.46, -0.96], [0.7, -1.2], [0.66, -0.72]]
  const glint = (time * 0.7) % 1
  return [
    { points: densify(spikes), fill: ICE },
    { points: roundedBox(-0.7, -0.86, 0.7, -0.68, 0.06), fill: ICE_DEEP },
    { points: star(-0.6 + glint * 1.2, -1.0, 0.1), fill: '#ffffff', noLine: true },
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
