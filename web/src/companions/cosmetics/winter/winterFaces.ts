import { CompanionFace } from '../cosmeticCatalog'
import { densify, puff, ring, roundedBox, type ClayPart, type Point } from '../clayShapes'

const FUR = '#ffffff'
const FROST = '#e6f4ff'
const ICICLE = '#bfe6ff'
const SCARF = '#e0404a'
const SCARF_STRIPE = '#ffffff'
const NOSE = '#ff3040'
const CHEEK = '#ff7a9a'
const STRAP = '#2a2633'
const FLAKE = 'rgba(210, 238, 255, 0.75)'
const FLAKE_RIM = '#8ccfff'

const beard = (time: number): ClayPart[] => [
  { points: puff(0, 0.62, 0.66, 0.42 + Math.sin(time * 3) * 0.02, 9, 0.1), fill: FUR },
  { points: puff(-0.2, 0.3, 0.24, 0.09, 4, 0.12), fill: FUR },
  { points: puff(0.2, 0.3, 0.24, 0.09, 4, 0.12), fill: FUR },
]

const scarf = (time: number): ClayPart[] => {
  const flap = Math.sin(time * 5) * 0.08
  const tail: Point[] = [[0.5, 0.62], [0.78, 0.7 + flap], [0.96, 0.98 + flap], [0.74, 1.04 + flap], [0.56, 0.8]]
  return [
    { points: roundedBox(-0.96, 0.44, 0.96, 0.7, 0.12), fill: SCARF },
    ...[-0.6, -0.2, 0.2, 0.6].map((x): ClayPart => ({ stroke: [[x, 0.46], [x + 0.1, 0.68]], color: SCARF_STRIPE, width: 0.07, bare: true })),
    { points: densify(tail), fill: SCARF },
    { stroke: [[0.82, 0.86 + flap], [0.7, 0.9 + flap]], color: SCARF_STRIPE, width: 0.06, bare: true },
  ]
}

const reindeerNose = (time: number): ClayPart[] => {
  const glow = 0.5 + 0.5 * Math.sin(time * 3)
  return [
    { points: ring(0, 0.12, 0.3 + glow * 0.08, 0.28 + glow * 0.08, 14), fill: `rgba(255, 80, 80, ${0.18 + glow * 0.2})`, noLine: true },
    { points: ring(0, 0.12, 0.17, 0.15, 12), fill: NOSE },
    { stroke: [[-0.07, 0.06], [-0.02, 0.04]], color: '#ffffff', width: 0.06, bare: true },
  ]
}

const frostyCheeks = (time: number): ClayPart[] => {
  const breath = (time % 3) / 3
  const cloud: ClayPart[] = breath < 0.5 ? [{ points: puff(0.4 + breath * 0.8, 0.3 - breath * 0.3, 0.12 + breath * 0.3, 0.08 + breath * 0.18, 5, 0.15), fill: FROST, alpha: 1 - breath * 2, lineScale: 0.4 }] : []
  return [
    ...[-0.5, 0.5].map((x): ClayPart => ({ points: ring(x, 0.18, 0.16, 0.1, 10), fill: CHEEK, noLine: true, alpha: 0.8 })),
    ...cloud,
  ]
}

const skiGoggles = (time: number): ClayPart[] => {
  const hue = (time * 60) % 360
  return [
    { stroke: [[-1.0, -0.14], [-0.7, -0.14]], color: STRAP, width: 0.14 },
    { stroke: [[0.7, -0.14], [1.0, -0.14]], color: STRAP, width: 0.14 },
    { points: roundedBox(-0.76, -0.38, 0.76, 0.1, 0.22), fill: `hsl(${hue}, 80%, 62%)` },
    { points: roundedBox(-0.62, -0.3, 0.62, 0.02, 0.16), fill: `hsl(${(hue + 60) % 360}, 85%, 72%)`, lineScale: 0.5 },
    { stroke: [[-0.46, -0.24], [-0.2, -0.04]], color: 'rgba(255, 255, 255, 0.8)', width: 0.06, bare: true },
  ]
}

const frostyMustache = (time: number): ClayPart[] => {
  const wiggle = Math.sin(time * 6) * 0.04
  return [
    { points: [[0, 0.1], [-0.22, 0.03], [-0.5, 0.06], [-0.72, 0.22 + wiggle], [-0.46, 0.34], [-0.22, 0.27], [0, 0.24], [0.22, 0.27], [0.46, 0.34], [0.72, 0.22 - wiggle], [0.5, 0.06], [0.22, 0.03]], fill: FUR },
    ...[-0.5, -0.28, 0.28, 0.5].map((x, index): ClayPart => ({ points: densify([[x - 0.05, 0.3], [x, 0.44 + (index % 2) * 0.08], [x + 0.05, 0.3]]), fill: ICICLE, lineScale: 0.4 })),
  ]
}

const snowflakeGlasses = (time: number): ClayPart[] => {
  const flake = (cx: number, cy: number, size: number): ClayPart[] =>
    [0, 1, 2].map((index): ClayPart => {
      const angle = (index * Math.PI) / 3 + time * 0.6
      return { stroke: [[cx - Math.cos(angle) * size, cy - Math.sin(angle) * size], [cx + Math.cos(angle) * size, cy + Math.sin(angle) * size]], color: '#ffffff', width: 0.035, bare: true }
    })
  return [
    { stroke: [[-0.1, -0.14], [0.1, -0.14]], color: FLAKE_RIM, width: 0.07 },
    ...[-0.33, 0.33].map((x): ClayPart => ({ points: ring(x, -0.12, 0.25, 0.23, 18), fill: FLAKE })),
    { eyes: true },
    ...[-0.33, 0.33].map((x): ClayPart => ({ stroke: ring(x, -0.12, 0.25, 0.23, 18), color: FLAKE_RIM, width: 0.07, closed: true })),
    ...flake(-0.47, -0.24, 0.07),
    ...flake(0.47, -0.24, 0.07),
  ]
}

export const WINTER_FACES: Partial<Record<CompanionFace, (time: number) => ClayPart[]>> = {
  [CompanionFace.WhiteBeard]: beard,
  [CompanionFace.Scarf]: scarf,
  [CompanionFace.ReindeerNose]: reindeerNose,
  [CompanionFace.FrostyCheeks]: frostyCheeks,
  [CompanionFace.SkiGoggles]: skiGoggles,
  [CompanionFace.FrostyMustache]: frostyMustache,
  [CompanionFace.SnowflakeGlasses]: snowflakeGlasses,
}
