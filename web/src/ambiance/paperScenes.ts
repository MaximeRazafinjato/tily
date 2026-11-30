const HILLS = ['#22325a', '#2b3f6e', '#364d83']
const PAPER = '#f3eee3'
const PAPER_SHADE = '#ddd5c3'
const RED = '#c8453b'
const GREEN = '#3d7a5c'
const DARK_GREEN = '#2c5c45'
const GOLD = '#e9b44c'
const BROWN = '#7a5236'
const WARM = '255, 200, 120'
const WALLS = ['#3a2230', '#3a2c26', '#232c46', '#38222a', '#22332e', '#3a3022']
const VILLAGE_SKY = ['#04061a', '#141a40', '#241f48']
const VILLAGE_HILLS = ['#0f1532', '#141b3c', '#1a2246']
const VILLAGE_TREES = ['#0e1c1f', '#132824']
const MOONLIT_SNOW = '#cfd2de'
const MOONLIT_SHADE = '#a9adbf'
const BULBS = ['#ff6a5a', '#ffd84a', '#7ad97a', '#6ab4ff']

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

export const paperTree = (context: CanvasRenderingContext2D, x: number, base: number, size: number, color: string, lights: boolean): void => {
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
  if (!lights) {
    return
  }
  for (let index = 0; index < 6; index++) {
    const tier = index % 3
    const bx = x + (hashUnit(index, x) - 0.5) * size * (0.4 - tier * 0.1)
    const by = base - size * (0.3 + tier * 0.28)
    glow(context, bx, by, size * 0.12, '255, 210, 120', 0.6)
    context.fillStyle = BULBS[index % BULBS.length]
    context.beginPath()
    context.arc(bx, by, Math.max(1.5, size * 0.025), 0, Math.PI * 2)
    context.fill()
  }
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
    paperTree(context, hashUnit(index, 7) * width, height * (0.7 + hashUnit(index, 8) * 0.04), height * (0.14 + hashUnit(index, 9) * 0.07), VILLAGE_TREES[index % 2], false)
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

export const fireplaceGeometry = (width: number, height: number) => {
  const floor = height * 0.86
  const centerX = width / 2
  const outer = Math.min(width * 0.46, height * 0.95)
  const opening = outer * 0.58
  return { floor, centerX, outer, opening, top: floor - outer * 0.58 }
}

export const paintPaperFireplace = (context: CanvasRenderingContext2D, width: number, height: number): void => {
  const { floor, centerX, outer, opening, top } = fireplaceGeometry(width, height)
  context.fillStyle = '#3a1f2a'
  context.fillRect(0, 0, width, height)
  context.fillStyle = 'rgba(255, 230, 200, 0.05)'
  for (let x = 0; x < width; x += 40) {
    for (let y = (x / 40) % 2 ? 20 : 0; y < height; y += 40) {
      context.beginPath()
      context.arc(x, y, 6, 0, Math.PI * 2)
      context.fill()
    }
  }
  cut(context, () => context.rect(0, floor, width, height - floor), '#5a3a28', 3)
  cut(context, () => context.rect(centerX - outer / 2, top, outer, floor - top), PAPER_SHADE, 8)
  for (let row = 0; row < 6; row++) {
    for (let column = 0; column < 8; column++) {
      const bx = centerX - outer / 2 + column * (outer / 7) - (row % 2 ? outer / 14 : 0)
      context.fillStyle = 'rgba(120, 100, 80, 0.18)'
      context.fillRect(Math.max(centerX - outer / 2, bx), top + row * ((floor - top) / 6), Math.min(outer / 7 - 3, centerX + outer / 2 - bx), 2)
    }
  }
  cut(context, () => context.rect(centerX - outer * 0.58, top - height * 0.05, outer * 1.16, height * 0.06), BROWN, 6)
  cut(context, () => {
    context.moveTo(centerX - opening / 2, floor)
    context.lineTo(centerX - opening / 2, floor - opening * 0.55)
    context.arc(centerX, floor - opening * 0.55, opening / 2, Math.PI, 0)
    context.lineTo(centerX + opening / 2, floor)
    context.closePath()
  }, '#1e0e12', 2)
  cut(context, () => context.roundRect(centerX - opening * 0.38, floor - opening * 0.1, opening * 0.76, opening * 0.1, opening * 0.05), BROWN, 2)
  ;[-0.38, -0.13, 0.13, 0.38].forEach((share, index) => {
    const x = centerX + share * outer
    const y = top
    cut(context, () => {
      context.rect(x - 9, y, 18, 34)
      context.roundRect(x - 9, y + 26, 28, 16, 8)
    }, index % 2 ? GREEN : RED, 3)
    cut(context, () => context.rect(x - 11, y - 2, 22, 9), PAPER, 2)
  })
  paperTree(context, width * 0.86, floor, height * 0.5, GREEN, true)
  ;[0.8, 0.9].forEach((share, index) => cut(context, () => context.rect(width * share - 14, floor - 26 - index * 4, 28 + index * 6, 26 + index * 4), index ? GOLD : RED, 3))
  grain(context, width, height)
}

export const drawPaperFire = (context: CanvasRenderingContext2D, width: number, height: number, time: number): void => {
  const { floor, centerX, opening } = fireplaceGeometry(width, height)
  const base = floor - opening * 0.08
  const flicker = 0.88 + Math.sin(time * 8) * 0.06 + Math.sin(time * 19) * 0.05
  glow(context, centerX, base - opening * 0.2, Math.max(width, height) * 0.55 * flicker, '255, 140, 60', 0.2)
  glow(context, centerX, base - opening * 0.15, opening * 0.7, '255, 190, 110', 0.55 * flicker)
  ;[
    [RED, 1],
    [GOLD, 0.68],
    ['#fff1c9', 0.36],
  ].forEach(([color, scale], layer) => {
    const size = opening * 0.42 * Number(scale)
    context.save()
    context.shadowColor = 'rgba(6, 10, 22, 0.4)'
    context.shadowBlur = 6
    context.shadowOffsetY = 3
    context.fillStyle = String(color)
    context.beginPath()
    context.moveTo(centerX - size * 0.7, base)
    for (let tongue = 0; tongue <= 4; tongue++) {
      const x = centerX - size * 0.7 + (tongue / 4) * size * 1.4
      const sway = Math.sin(time * 3 + tongue * 1.7 + layer) * size * 0.08
      context.quadraticCurveTo(x - size * 0.18, base - size * (0.6 + (tongue % 2) * 0.5), x + sway, base - size * (tongue % 2 ? 1.25 : 0.7) * flicker)
    }
    context.lineTo(centerX + size * 0.7, base)
    context.closePath()
    context.fill()
    context.restore()
  })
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
    paperTree(context, (index / Math.round(width / 45)) * width + hashUnit(index, 1) * 30, horizon + 4, height * (0.12 + hashUnit(index, 2) * 0.08), index % 2 ? GREEN : DARK_GREEN, false)
  }
  cut(context, () => context.rect(0, horizon, width, height - horizon), '#22365c', 4)
  context.fillStyle = 'rgba(220, 235, 255, 0.14)'
  for (let index = 0; index < 8; index++) {
    context.fillRect(hashUnit(index, 3) * width, horizon + 14 + hashUnit(index, 4) * (height - horizon - 40), 40 + hashUnit(index, 5) * 120, 2)
  }
  cut(context, () => hill(context, width, height, height * 0.9, height * 0.012, 2), PAPER, 6)
  grain(context, width, height)
}

export const drawPaperSnow = (context: CanvasRenderingContext2D, width: number, height: number, time: number, count: number): void => {
  context.fillStyle = PAPER
  for (let index = 0; index < count; index++) {
    const speed = 14 + (index % 5) * 6
    const y = (time * speed + hashUnit(index, 11) * height) % height
    const x = hashUnit(index, 12) * width + Math.sin(time * 0.7 + index) * 8
    const size = 1.2 + (index % 3)
    context.beginPath()
    context.arc(x, y, size, 0, Math.PI * 2)
    context.fill()
  }
}

export const drawPaperSleigh = (context: CanvasRenderingContext2D, x: number, y: number, size: number, time: number): void => {
  context.save()
  context.translate(x, y)
  for (let index = 0; index < 6; index++) {
    const phase = (time * 1.4 + index / 6) % 1
    glow(context, -size * (1.4 + phase * 3), size * (0.2 + Math.sin(index * 2) * 0.3), size * 0.5 * (1 - phase), '255, 216, 120', 0.7 * (1 - phase))
  }
  context.shadowColor = 'rgba(6, 10, 22, 0.5)'
  context.shadowBlur = 6
  context.shadowOffsetY = 3
  context.fillStyle = BROWN
  ;[0, 1, 2].forEach((index) => {
    const dx = size * (1.9 + index * 1.55)
    const gallop = Math.sin(time * 10 + index) * size * 0.12
    context.beginPath()
    context.ellipse(dx, gallop * 0.3, size * 0.55, size * 0.26, 0, 0, Math.PI * 2)
    context.ellipse(dx + size * 0.62, -size * 0.32 + gallop * 0.3, size * 0.2, size * 0.16, 0, 0, Math.PI * 2)
    context.rect(dx - size * 0.42, size * 0.05, size * 0.09, size * 0.45 + gallop)
    context.rect(dx + size * 0.32, size * 0.05, size * 0.09, size * 0.45 - gallop)
    context.rect(dx + size * 0.55, -size * 0.75, size * 0.05, size * 0.3)
    context.rect(dx + size * 0.7, -size * 0.75, size * 0.05, size * 0.3)
    context.fill()
  })
  context.fillStyle = RED
  context.beginPath()
  context.arc(size * 4.9 + size * 0.85, -size * 0.32, size * 0.08, 0, Math.PI * 2)
  context.fill()
  context.beginPath()
  context.moveTo(-size * 1.2, -size * 0.6)
  context.quadraticCurveTo(-size * 1.3, size * 0.5, -size * 0.6, size * 0.5)
  context.lineTo(size * 1.1, size * 0.5)
  context.quadraticCurveTo(size * 1.4, -size * 0.1, size, -size * 0.2)
  context.lineTo(-size * 0.8, -size * 0.2)
  context.closePath()
  context.fill()
  context.fillStyle = GOLD
  context.fillRect(-size * 1.1, size * 0.62, size * 2.4, size * 0.1)
  context.fillStyle = '#c28a52'
  context.beginPath()
  context.ellipse(-size * 0.9, -size * 0.55, size * 0.4, size * 0.45, -0.2, 0, Math.PI * 2)
  context.fill()
  context.fillStyle = RED
  context.beginPath()
  context.ellipse(size * 0.1, -size * 0.45, size * 0.42, size * 0.38, 0, 0, Math.PI * 2)
  context.fill()
  context.fillStyle = '#ffd2b0'
  context.beginPath()
  context.arc(size * 0.15, -size * 0.95, size * 0.24, 0, Math.PI * 2)
  context.fill()
  context.fillStyle = PAPER
  context.beginPath()
  context.ellipse(size * 0.18, -size * 0.78, size * 0.24, size * 0.16, 0, 0, Math.PI)
  context.fill()
  context.fillStyle = RED
  context.beginPath()
  context.moveTo(-size * 0.12, -size * 1.08)
  context.lineTo(size * 0.38, -size * 1.5)
  context.lineTo(size * 0.42, -size * 1.08)
  context.closePath()
  context.fill()
  context.fillStyle = PAPER
  context.fillRect(-size * 0.14, -size * 1.14, size * 0.6, size * 0.1)
  context.beginPath()
  context.arc(size * 0.4, -size * 1.52, size * 0.08, 0, Math.PI * 2)
  context.fill()
  context.restore()
}
