import { BlobMood, clamp, type Blob, type World } from '../blobModel'
import { densify, drawClayParts, mirror, puff, ring, roundedBox, star, tracePath, type ClayPart, type Point } from '../cosmetics/clayShapes'

export const SANTA_CONTEXT = 500_000
const BEARD_START_CONTEXT = 20_000
const DONE_GIFT_S = 1.6
const SNOWMAN_SNOW = 0.55

const RED = '#e0404a'
const FUR = '#ffffff'
const FUR_SHADE = '#e6ecf5'
const ELF_GREEN = '#3fae5a'
const DARK_GREEN = '#2c8a45'
const GOLD = '#ffd84a'
const SACK = '#c28a52'
const SACK_DARK = '#9a6a3a'
const NIGHT_BLUE = '#6a7fd8'
const CANDLE = '#fff3d6'
const FLAME = '#ffb020'
const COCOA = '#7a4a2a'
const MUG = '#f07a70'
const COAL = '#2a2633'
const CARROT = '#ff8a3a'
const BELT = '#2a2633'

const sway = (time: number, speed: number, amount: number): number => Math.sin(time * speed) * amount

const santaHat = (time: number): ClayPart[] => {
  const tip = sway(time, 2.6, 0.06)
  return [
    { points: densify([[-0.7, -0.78], [-0.48, -1.3], [-0.05, -1.62], [0.42, -1.66], [0.82 + tip, -1.42], [1.02 + tip, -1.06], [0.8 + tip, -1.18], [0.5, -1.32], [0.62, -0.78]]), fill: RED },
    { points: roundedBox(-0.8, -0.96, 0.8, -0.64, 0.16), fill: FUR },
    { points: puff(1.04 + tip, -0.98, 0.21, 0.2, 6, 0.12), fill: FUR },
  ]
}

const elfHat = (time: number): ClayPart[] => {
  const tip = sway(time, 3.4, 0.08)
  return [
    { points: densify([[-0.66, -0.8], [-0.3, -1.45], [0.1 + tip, -2.05], [0.42 + tip, -2.12], [0.3, -1.6], [0.66, -0.8]]), fill: ELF_GREEN },
    ...[-0.5, -0.16, 0.18, 0.52].map((x, index): ClayPart => ({ points: roundedBox(x - 0.17, -0.94, x + 0.17, -0.66, 0.06), fill: index % 2 ? FUR : RED, lineScale: 0.6 })),
    { points: ring(0.46 + tip, -2.12, 0.13, 0.13, 10), fill: GOLD, lineScale: 0.7 },
  ]
}

const nightcap = (time: number): ClayPart[] => {
  const tip = sway(time, 1.8, 0.05)
  return [
    { points: densify([[-0.68, -0.78], [-0.4, -1.32], [0.1, -1.55], [0.6 + tip, -1.42], [0.98 + tip, -1.0], [1.08 + tip, -0.62], [0.86 + tip, -0.8], [0.6, -1.1], [0.66, -0.78]]), fill: NIGHT_BLUE },
    ...[[-0.3, -1.22], [0.18, -1.36], [0.62, -1.12]].map(([x, y]): ClayPart => ({ points: star(x, y, 0.09), fill: GOLD, lineScale: 0.4 })),
    { points: roundedBox(-0.76, -0.92, 0.76, -0.66, 0.13), fill: '#a8b8f0' },
    { points: puff(1.08 + tip, -0.55, 0.16, 0.16, 6, 0.1), fill: FUR },
  ]
}

const ELF_EAR: Point[] = [[-0.82, -0.42], [-1.42, -0.86], [-1.2, -0.5], [-0.88, -0.12]]

const elfBack = (color: string): ClayPart[] => [
  { points: ELF_EAR, fill: color },
  { points: mirror(ELF_EAR), fill: color },
]

const elfShoes = (time: number): ClayPart[] =>
  [-1, 1].flatMap((side): ClayPart[] => {
    const curl = sway(time, 6, 0.04)
    return [
      { points: densify([[side * 0.12, 0.82], [side * 0.55, 0.78], [side * 0.86, 0.7 + curl], [side * 0.92, 0.56 + curl], [side * 0.78, 0.66], [side * 0.6, 1.0], [side * 0.12, 1.0]]), fill: DARK_GREEN },
      { points: ring(side * 0.92, 0.52 + curl, 0.08, 0.08, 8), fill: GOLD, lineScale: 0.5 },
    ]
  })

const sack = (x: number, y: number, size: number, peek: boolean): ClayPart[] => [
  ...(peek ? [{ points: star(x - size * 0.1, y - size * 1.05, size * 0.38), fill: GOLD } satisfies ClayPart] : []),
  { points: puff(x, y, size * 0.82, size * 0.92, 7, 0.06), fill: SACK },
  { points: ring(x, y - size * 0.78, size * 0.34, size * 0.12, 10), fill: SACK_DARK, lineScale: 0.6 },
  { stroke: [[x - size * 0.3, y - size * 0.7], [x + size * 0.1, y - size * 0.55], [x + size * 0.35, y - size * 0.7]], color: '#e0c28a', width: 0.05, bare: true },
]

const giftBox = (x: number, y: number, width: number, height: number, lid: number, paper: string, ribbon: string): ClayPart[] => [
  { points: roundedBox(x - width / 2, y - height, x + width / 2, y, 0.05), fill: paper },
  { points: roundedBox(x - width * 0.09, y - height, x + width * 0.09, y, 0.02), fill: ribbon, lineScale: 0.5 },
  { points: roundedBox(x - width * 0.58, y - height - 0.14 - lid, x + width * 0.58, y - height + 0.02 - lid, 0.05), fill: paper },
  { points: roundedBox(x - width * 0.09, y - height - 0.14 - lid, x + width * 0.09, y - height + 0.02 - lid, 0.02), fill: ribbon, lineScale: 0.5 },
  { points: densify([[x, y - height - 0.14 - lid], [x - 0.28, y - height - 0.36 - lid], [x - 0.3, y - height - 0.16 - lid]]), fill: ribbon, lineScale: 0.6 },
  { points: densify([[x, y - height - 0.14 - lid], [x + 0.28, y - height - 0.36 - lid], [x + 0.3, y - height - 0.16 - lid]]), fill: ribbon, lineScale: 0.6 },
]

const hand = (x: number, y: number, color: string): ClayPart => ({ points: ring(x, y, 0.14, 0.14, 10), fill: color, lineScale: 0.8 })

const candle = (time: number, color: string): ClayPart[] => {
  const flicker = 1 + Math.sin(time * 17) * 0.08 + Math.sin(time * 29) * 0.05
  return [
    { points: ring(0.9, 0.5, 0.34, 0.1, 14), fill: GOLD },
    { points: roundedBox(0.8, -0.02, 1.0, 0.46, 0.04), fill: CANDLE },
    { points: densify([[0.9, -0.36 * flicker], [0.82, -0.12], [0.9, -0.02], [0.98, -0.12]]), fill: FLAME, lineScale: 0.5 },
    hand(0.74, 0.46, color),
  ]
}

const mug = (side: number, color: string): ClayPart[] => {
  const x = side * 0.95
  return [
    { points: ring(x + side * 0.24, 0.2, 0.12, 0.14, 10), fill: MUG, lineScale: 0.7 },
    { points: roundedBox(x - 0.22, -0.02, x + 0.22, 0.46, 0.08), fill: MUG },
    { points: puff(x, -0.04, 0.24, 0.12, 6, 0.12), fill: FUR },
    { points: roundedBox(x - 0.16, 0.02, x + 0.16, 0.1, 0.03), fill: COCOA, noLine: true },
    hand(x - side * 0.22, 0.3, color),
  ]
}

const beard = (length: number, faceX: number): ClayPart[] => {
  const width = 0.42 + length * 0.36
  const depth = 0.18 + length * 0.62
  return [
    { points: puff(faceX, 0.48 + depth * 0.4, width, depth * 0.55 + 0.06, 8, 0.09), fill: FUR },
    { points: puff(faceX - 0.18, 0.36, 0.2, 0.08, 4, 0.1), fill: FUR_SHADE, lineScale: 0.5 },
    { points: puff(faceX + 0.18, 0.36, 0.2, 0.08, 4, 0.1), fill: FUR_SHADE, lineScale: 0.5 },
  ]
}

const santaBelt = (): ClayPart[] => [
  { points: roundedBox(-1.2, 0.5, 1.2, 0.72, 0.02), fill: BELT, noLine: true },
  { points: roundedBox(-0.2, 0.44, 0.2, 0.78, 0.05), fill: GOLD, lineScale: 0.6 },
  { points: roundedBox(-0.09, 0.53, 0.09, 0.69, 0.02), fill: BELT, noLine: true },
]

const snowCap = (snow: number): ClayPart[] => [{ points: puff(0, -0.9 - snow * 0.12, 0.3 + snow * 0.5, 0.1 + snow * 0.24, 6, 0.1), fill: FUR }]

const snowmanDetails = (faceX: number): ClayPart[] => [
  ...[0.36, 0.64].map((y): ClayPart => ({ points: ring(0, y, 0.07, 0.07, 8), fill: COAL, lineScale: 0.4 })),
  { points: densify([[faceX - 0.02, 0.06], [faceX + 0.34, 0.16], [faceX - 0.02, 0.24]]), fill: CARROT, lineScale: 0.6 },
]

export const isSanta = (blob: Blob): boolean => !blob.parent && (blob.context ?? 0) >= SANTA_CONTEXT

const beardLength = (blob: Blob): number => clamp(((blob.context ?? 0) - BEARD_START_CONTEXT) / (SANTA_CONTEXT - BEARD_START_CONTEXT), 0, 1)

export const winterHatOf = (world: World, blob: Blob, night: boolean): ((time: number) => ClayPart[]) | null => {
  if (!world.winter) {
    return null
  }
  if (blob.parent) {
    return elfHat
  }
  if (night && blob.mood !== BlobMood.Working) {
    return nightcap
  }
  return isSanta(blob) ? santaHat : null
}

export const drawWinterHat = (context: CanvasRenderingContext2D, hat: (time: number) => ClayPart[], time: number, radius: number, top: number): void => {
  context.save()
  context.translate(0, (top + 1) * radius)
  drawClayParts(context, hat(time), time, radius)
  context.restore()
}

const drawParts = (context: CanvasRenderingContext2D, parts: ClayPart[], time: number, radius: number): void => {
  if (parts.length === 0) {
    return
  }
  context.save()
  drawClayParts(context, parts, time, radius)
  context.restore()
}

const clipped = (context: CanvasRenderingContext2D, outline: Point[], draw: () => void): void => {
  context.save()
  tracePath(context, outline, true, true)
  context.clip()
  draw()
  context.restore()
}

export const drawWinterBehind = (context: CanvasRenderingContext2D, world: World, blob: Blob, radius: number, time: number, color: string): void => {
  if (!world.winter) {
    return
  }
  if (blob.parent) {
    drawParts(context, [...elfBack(color), ...(blob.leaving ? [] : sack(0.72, -0.3, 0.55, false))], time, radius)
    return
  }
  if (isSanta(blob)) {
    drawParts(context, sack(0.86, -0.52, 0.78, true), time, radius)
  }
}

export const drawWinterBody = (context: CanvasRenderingContext2D, world: World, blob: Blob, radius: number, time: number, outline: Point[]): void => {
  if (!world.winter) {
    return
  }
  if (isSanta(blob)) {
    clipped(context, outline, () => drawClayParts(context, santaBelt(), time, radius))
  }
  if (blob.snow > SNOWMAN_SNOW) {
    clipped(context, outline, () => {
      context.globalAlpha = clamp((blob.snow - SNOWMAN_SNOW) / (1 - SNOWMAN_SNOW), 0, 1) * 0.92
      context.fillStyle = FUR
      context.fillRect(-radius * 2, -radius * 2, radius * 4, radius * 4)
    })
  }
}

export const drawWinterFace = (context: CanvasRenderingContext2D, world: World, blob: Blob, radius: number, time: number, faceX: number): void => {
  if (!world.winter) {
    return
  }
  const length = beardLength(blob)
  if (!blob.parent && length > 0) {
    drawParts(context, beard(length, faceX / radius), time, radius)
  }
  if (blob.snow > 0.85) {
    drawParts(context, snowmanDetails(faceX / radius), time, radius)
  }
}

export const drawWinterFront = (context: CanvasRenderingContext2D, world: World, blob: Blob, radius: number, time: number, color: string, night: boolean, dragged: boolean): void => {
  if (!world.winter) {
    return
  }
  const parts: ClayPart[] = []
  if (blob.parent) {
    parts.push(...elfShoes(time))
    if (blob.leaving) {
      parts.push(...giftBox(0, 0.86, 0.66, 0.5, 0, RED, GOLD), hand(-0.36, 0.56, color), hand(0.36, 0.56, color))
    }
  }
  if (!dragged && blob.mood === BlobMood.Done && blob.moodTime < DONE_GIFT_S) {
    const open = clamp(blob.moodTime / 0.6, 0, 1)
    parts.push(...giftBox(0, 1.0, 0.78, 0.42, open * open * 1.5, '#5ab4ff', RED))
  }
  if (!dragged && blob.cheers > 0) {
    parts.push(...mug(blob.highFiveWith && blob.highFiveWith.x < blob.x ? -1 : 1, color))
  } else if (!dragged && night && !blob.parent && blob.mood !== BlobMood.Working) {
    parts.push(...candle(time, color))
  }
  if (blob.snow > 0.04) {
    parts.push(...snowCap(blob.snow))
  }
  drawParts(context, parts, time, radius)
}
