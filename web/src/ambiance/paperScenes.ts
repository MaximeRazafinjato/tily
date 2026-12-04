const HILLS = ['#22325a', '#2b3f6e', '#364d83']
const PAPER = '#f3eee3'
const GREEN = '#3d7a5c'
const DARK_GREEN = '#2c5c45'
const BROWN = '#7a5236'
const WARM = '255, 200, 120'
const WALLS = ['#3a2230', '#3a2c26', '#232c46', '#38222a', '#22332e', '#3a3022']
const VILLAGE_SKY = ['#04061a', '#141a40', '#241f48']
const VILLAGE_HILLS = ['#0f1532', '#141b3c', '#1a2246']
const VILLAGE_TREES = ['#0e1c1f', '#132824']
const MOONLIT_SNOW = '#cfd2de'
const MOONLIT_SHADE = '#a9adbf'

export const hashUnit = (a: number, b: number): number => {
  const value = Math.sin(a * 12.9898 + b * 78.233) * 43758.5453
  return value - Math.floor(value)
}

export const glow = (context: CanvasRenderingContext2D, x: number, y: number, radius: number, rgb: string, strength: number): void => {
  const gradient = context.createRadialGradient(x, y, 0, x, y, radius)
  gradient.addColorStop(0, `rgba(${rgb}, ${strength})`)
  gradient.addColorStop(1, `rgba(${rgb}, 0)`)
  context.fillStyle = gradient
  context.fillRect(x - radius, y - radius, radius * 2, radius * 2)
}

const cut = (context: CanvasRenderingContext2D, draw: () => void, fill: string, lift = 4): void => {
  context.save()
  context.shadowColor = 'rgba(6, 10, 22, 0.5)'
  context.shadowBlur = lift * 2.5
  context.shadowOffsetY = lift
  context.fillStyle = fill
  context.beginPath()
  draw()
  context.fill()
  context.restore()
}

const hill = (context: CanvasRenderingContext2D, width: number, height: number, top: number, amplitude: number, seed: number): void => {
  context.moveTo(0, height)
  context.lineTo(0, top)
  for (let x = 0; x <= width; x += width / 8) {
    context.quadraticCurveTo(x - width / 16, top + Math.sin(x / width * 5 + seed) * amplitude - amplitude * 0.6, x, top + Math.sin(x / width * 5 + seed) * amplitude)
  }
  context.lineTo(width, height)
  context.closePath()
}

const grain = (context: CanvasRenderingContext2D, width: number, height: number): void => {
  context.save()
  context.globalAlpha = 0.045
  for (let index = 0; index < (width * height) / 110; index++) {
    context.fillStyle = index % 2 ? '#ffffff' : '#000000'
    context.fillRect(hashUnit(index, 1) * width, hashUnit(index, 2) * height, 1.2, 1.2)
  }
  context.restore()
}

const stars = (context: CanvasRenderingContext2D, width: number, height: number, count: number): void => {
  context.fillStyle = PAPER
  for (let index = 0; index < count; index++) {
    const x = hashUnit(index, 3) * width
    const y = hashUnit(index, 4) * height * 0.5
    const size = 0.8 + hashUnit(index, 5) * 2.2
    context.beginPath()
    context.moveTo(x, y - size * 2)
    context.lineTo(x + size * 0.45, y)
    context.lineTo(x, y + size * 2)
    context.lineTo(x - size * 0.45, y)
    context.closePath()
    context.fill()
  }
}

export const paperTree = (context: CanvasRenderingContext2D, x: number, base: number, size: number, color: string): void => {
  cut(context, () => {
    for (let tier = 0; tier < 3; tier++) {
      const y = base - size * (0.25 + tier * 0.28)
      const half = size * (0.32 - tier * 0.07)
      context.moveTo(x - half, y)
      context.lineTo(x, y - size * 0.42)
      context.lineTo(x + half, y)
      context.closePath()
    }
    context.rect(x - size * 0.05, base - size * 0.26, size * 0.1, size * 0.26)
  }, color, 3)
}

const house = (context: CanvasRenderingContext2D, x: number, base: number, width: number, height: number, wall: string, seed: number): void => {
  const roof = width * 0.55
  if (hashUnit(seed, 6) > 0.35) {
    cut(context, () => context.rect(x + width * 0.66, base - height - roof * 0.9, width * 0.14, roof * 0.6), BROWN, 3)
  }
  cut(context, () => context.rect(x, base - height, width, height), wall, 5)
  cut(context, () => {
    context.moveTo(x - width * 0.12, base - height + 4)
    context.lineTo(x + width / 2, base - height - roof)
    context.lineTo(x + width * 1.12, base - height + 4)
    context.closePath()
  }, MOONLIT_SNOW, 4)
  const size = width * 0.2
  ;[0.2, 0.6].forEach((share, index) => {
    const wx = x + width * share
    const wy = base - height * 0.66
    if (hashUnit(seed, index) > 0.15) {
      glow(context, wx + size / 2, wy + size * 0.6, size * 3.6, WARM, 0.55)
      context.fillStyle = '#ffd98a'
    } else {
      context.fillStyle = '#2a2638'
    }
    context.beginPath()
    context.roundRect(wx, wy, size, size * 1.2, [size / 2, size / 2, 2, 2])
    context.fill()
  })
  context.fillStyle = '#1a1220'
  context.beginPath()
  context.roundRect(x + width * 0.4, base - height * 0.38, width * 0.2, height * 0.38, [width * 0.1, width * 0.1, 0, 0])
  context.fill()
  cut(context, () => context.arc(x + width / 2, base - height * 0.5, width * 0.07, 0, Math.PI * 2), DARK_GREEN, 1)
}

const lamp = (context: CanvasRenderingContext2D, x: number, base: number, size: number): void => {
  glow(context, x, base - size * 4.3, size * 6, WARM, 0.55)
  cut(context, () => {
    context.rect(x - size * 0.12, base - size * 4, size * 0.24, size * 4)
    context.roundRect(x - size * 0.45, base - size * 4.8, size * 0.9, size * 0.9, size * 0.2)
  }, '#2a2638', 2)
  context.fillStyle = '#ffd98a'
  context.fillRect(x - size * 0.3, base - size * 4.65, size * 0.6, size * 0.6)
}

export const villageGround = (height: number): number => height * 0.88

export const paintPaperVillage = (context: CanvasRenderingContext2D, width: number, height: number): void => {
  const sky = context.createLinearGradient(0, 0, 0, height)
  VILLAGE_SKY.forEach((color, index) => sky.addColorStop(index / (VILLAGE_SKY.length - 1), color))
  context.fillStyle = sky
  context.fillRect(0, 0, width, height)
  stars(context, width, height, Math.round(width / 9))
  const moonX = width * 0.74
  const moonY = height * 0.24
  const moonRadius = Math.min(width, height) * 0.11
  glow(context, moonX, moonY, moonRadius * 4, '200, 210, 255', 0.28)
  cut(context, () => context.arc(moonX, moonY, moonRadius, 0, Math.PI * 2), '#f2f0e6', 6)
  context.fillStyle = 'rgba(190, 185, 170, 0.35)'
  ;[[-0.3, -0.2, 0.22], [0.28, 0.12, 0.16], [-0.05, 0.4, 0.12]].forEach(([dx, dy, size]) => {
    context.beginPath()
    context.arc(moonX + dx * moonRadius, moonY + dy * moonRadius, size * moonRadius, 0, Math.PI * 2)
    context.fill()
  })
  VILLAGE_HILLS.forEach((color, index) => cut(context, () => hill(context, width, height, height * (0.55 + index * 0.07), height * 0.035, index * 2), color, 6))
  for (let index = 0; index < Math.round(width / 50); index++) {
    paperTree(context, hashUnit(index, 7) * width, height * (0.7 + hashUnit(index, 8) * 0.04), height * (0.14 + hashUnit(index, 9) * 0.07), VILLAGE_TREES[index % 2])
  }
  const ground = villageGround(height)
  const count = Math.max(4, Math.round(width / 160))
  const step = width / count
  for (let index = 0; index < count; index++) {
    const houseWidth = Math.min(step * 0.62, height * 0.2)
    house(context, step * index + (step - houseWidth) / 2, ground, houseWidth, houseWidth * (0.85 + hashUnit(index, 10) * 0.3), WALLS[index % WALLS.length], index)
  }
  cut(context, () => hill(context, width, height, ground, height * 0.012, 9), MOONLIT_SNOW, 6)
  for (let index = 0; index < count; index++) {
    lamp(context, step * index, ground + height * 0.02, Math.max(6, height * 0.02))
  }
  cut(context, () => hill(context, width, height, height * 0.95, height * 0.01, 4), MOONLIT_SHADE, 4)
  grain(context, width, height)
}

export const paintPaperAuroraBack = (context: CanvasRenderingContext2D, width: number, height: number): void => {
  const sky = context.createLinearGradient(0, 0, 0, height)
  sky.addColorStop(0, '#0b1228')
  sky.addColorStop(1, '#1a2a4a')
  context.fillStyle = sky
  context.fillRect(0, 0, width, height)
  stars(context, width, height, Math.round(width / 10))
}

export const drawPaperAurora = (context: CanvasRenderingContext2D, width: number, height: number, time: number): void => {
  context.save()
  context.globalCompositeOperation = 'lighter'
  ;[
    ['90, 255, 170', 0, 0.12],
    ['110, 190, 255', 1.8, 0.2],
    ['190, 120, 255', 3.6, 0.28],
  ].forEach(([rgb, phase, top]) => {
    const y0 = height * Number(top)
    context.fillStyle = `rgba(${rgb}, 0.07)`
    for (let band = 0; band < 3; band++) {
      context.beginPath()
      context.moveTo(0, y0 + band * 10)
      for (let x = 0; x <= width; x += width / 12) {
        context.lineTo(x, y0 + band * 10 + Math.sin(x / width * 6 + time * 0.25 + Number(phase) + band) * height * 0.05)
      }
      for (let x = width; x >= 0; x -= width / 12) {
        context.lineTo(x, y0 + band * 10 + height * 0.18 + Math.sin(x / width * 5 + time * 0.2 + Number(phase)) * height * 0.04)
      }
      context.closePath()
      context.fill()
    }
  })
  context.restore()
}

export const paintPaperAuroraFront = (context: CanvasRenderingContext2D, width: number, height: number): void => {
  const horizon = height * 0.68
  HILLS.forEach((color, index) => cut(context, () => hill(context, width, height, height * (0.52 + index * 0.06), height * 0.05, index * 3), color, 6))
  for (let index = 0; index < Math.round(width / 45); index++) {
    paperTree(context, (index / Math.round(width / 45)) * width + hashUnit(index, 1) * 30, horizon + 4, height * (0.12 + hashUnit(index, 2) * 0.08), index % 2 ? GREEN : DARK_GREEN)
  }
  cut(context, () => context.rect(0, horizon, width, height - horizon), '#22365c', 4)
  context.fillStyle = 'rgba(220, 235, 255, 0.14)'
  for (let index = 0; index < 8; index++) {
    context.fillRect(hashUnit(index, 3) * width, horizon + 14 + hashUnit(index, 4) * (height - horizon - 40), 40 + hashUnit(index, 5) * 120, 2)
  }
  cut(context, () => hill(context, width, height, height * 0.9, height * 0.012, 2), PAPER, 6)
  grain(context, width, height)
}

let snowSeedCache = new Float64Array(0)

const snowSeeds = (count: number): Float64Array => {
  if (snowSeedCache.length < count * 2) {
    snowSeedCache = Float64Array.from({ length: count * 2 }, (_, slot) => hashUnit(Math.floor(slot / 2), slot % 2 ? 12 : 11))
  }
  return snowSeedCache
}

export const drawPaperSnow = (context: CanvasRenderingContext2D, width: number, height: number, time: number, count: number): void => {
  context.fillStyle = PAPER
  const seeds = snowSeeds(count)
  context.beginPath()
  for (let index = 0; index < count; index++) {
    const speed = 14 + (index % 5) * 6
    const y = (time * speed + seeds[index * 2] * height) % height
    const x = seeds[index * 2 + 1] * width + Math.sin(time * 0.7 + index) * 8
    const size = 1.2 + (index % 3)
    context.moveTo(x + size, y)
    context.arc(x, y, size, 0, Math.PI * 2)
  }
  context.fill()
}
