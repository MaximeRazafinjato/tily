import { densify, ring, roundedBox, type ClayPart } from '../companions/cosmetics/clayShapes'

const RED = '#e0404a'

export const SLEIGH_WIDTH = 7.4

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
