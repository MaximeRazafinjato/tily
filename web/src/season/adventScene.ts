import { hashUnit, INK, puff, star, TAU, tracePath, type Point } from '../companions/cosmetics/clayShapes'

const MAX_PIXEL_RATIO = 2
const SNOW_LAYERS = [
  { count: 70, size: 1.2, speed: 18, drift: 8, alpha: 0.5 },
  { count: 45, size: 2, speed: 32, drift: 14, alpha: 0.75 },
  { count: 22, size: 3.2, speed: 52, drift: 22, alpha: 0.95 },
]
const HOUSE_COLORS = ['#c0453a', '#3f7a5a', '#d08a3a', '#5a6ab0', '#a8505a', '#4a8a8a']
const LIGHTS = ['#ff5a5a', '#ffd84a', '#5ad87a', '#5ab4ff', '#c77dff']

interface House {
  x: number
  width: number
  height: number
  roof: number
  color: string
  chimney: boolean
  windows: number
  seed: number
}

const clayFill = (context: CanvasRenderingContext2D, points: Point[], fill: string | CanvasGradient, line: number): void => {
  tracePath(context, points, true, true)
  context.fillStyle = fill
  context.fill()
  if (line > 0) {
    context.strokeStyle = INK
    context.lineWidth = line
    context.lineJoin = 'round'
    context.stroke()
  }
}

const scaled = (points: Point[], x: number, y: number, size: number): Point[] => points.map(([px, py]) => [x + px * size, y + py * size])

const housesFor = (width: number, height: number): House[] => {
  const houses: House[] = []
  let x = -width * 0.02
  let index = 0
  while (x < width * 1.02) {
    const houseWidth = width * (0.09 + hashUnit(index, 1, 5) * 0.06)
    houses.push({
      x,
      width: houseWidth,
      height: height * (0.13 + hashUnit(index, 2, 5) * 0.08),
      roof: height * (0.07 + hashUnit(index, 3, 5) * 0.05),
      color: HOUSE_COLORS[index % HOUSE_COLORS.length],
      chimney: hashUnit(index, 4, 5) > 0.35,
      windows: 1 + Math.floor(hashUnit(index, 5, 5) * 2.5),
      seed: index,
    })
    x += houseWidth * (0.92 + hashUnit(index, 6, 5) * 0.25)
    index++
  }
  return houses
}

const drawSky = (context: CanvasRenderingContext2D, width: number, height: number, time: number): void => {
  const sky = context.createLinearGradient(0, 0, 0, height)
  sky.addColorStop(0, '#0d1030')
  sky.addColorStop(0.55, '#2a2660')
  sky.addColorStop(1, '#4a3f7a')
  context.fillStyle = sky
  context.fillRect(0, 0, width, height)
  context.save()
  context.globalAlpha = 0.22
  for (let band = 0; band < 3; band++) {
    const gradient = context.createLinearGradient(0, height * 0.05, 0, height * 0.4)
    gradient.addColorStop(0, 'rgba(120, 255, 190, 0)')
    gradient.addColorStop(0.5, band === 1 ? 'rgba(140, 120, 255, 0.9)' : 'rgba(120, 255, 190, 0.9)')
    gradient.addColorStop(1, 'rgba(120, 255, 190, 0)')
    context.fillStyle = gradient
    context.beginPath()
    context.moveTo(0, height * 0.2)
    for (let x = 0; x <= width; x += width / 24) {
      context.lineTo(x, height * (0.14 + band * 0.04) + Math.sin(x / width * 6 + time * 0.25 + band) * height * 0.05)
    }
    context.lineTo(width, height * 0.42)
    context.lineTo(0, height * 0.42)
    context.closePath()
    context.fill()
  }
  context.restore()
  for (let index = 0; index < 90; index++) {
    const twinkle = 0.4 + 0.6 * Math.abs(Math.sin(time * (0.8 + hashUnit(index, 7, 1)) + index))
    context.globalAlpha = twinkle
    context.fillStyle = '#ffffff'
    const x = hashUnit(index, 1, 1) * width
    const y = hashUnit(index, 2, 1) * height * 0.5
    const size = 0.6 + hashUnit(index, 3, 1) * 1.6
    if (size > 1.8) {
      clayFill(context, scaled(star(0, 0, 1, 0.3), x, y, size * 2.2), '#ffffff', 0)
    } else {
      context.fillRect(x, y, size, size)
    }
  }
  context.globalAlpha = 1
  const moonX = width * 0.82
  const moonY = height * 0.16
  const moon = Math.min(width, height) * 0.06
  const glow = context.createRadialGradient(moonX, moonY, moon * 0.5, moonX, moonY, moon * 3.2)
  glow.addColorStop(0, 'rgba(255, 245, 200, 0.35)')
  glow.addColorStop(1, 'rgba(255, 245, 200, 0)')
  context.fillStyle = glow
  context.fillRect(moonX - moon * 4, moonY - moon * 4, moon * 8, moon * 8)
  context.beginPath()
  context.arc(moonX, moonY, moon, 0, TAU)
  context.fillStyle = '#fff6d8'
  context.fill()
  context.strokeStyle = INK
  context.lineWidth = 2.5
  context.stroke()
  context.fillStyle = 'rgba(200, 190, 150, 0.5)'
  ;[[-0.3, -0.2, 0.22], [0.25, 0.1, 0.16], [-0.1, 0.4, 0.12]].forEach(([dx, dy, size]) => {
    context.beginPath()
    context.arc(moonX + dx * moon, moonY + dy * moon, size * moon, 0, TAU)
    context.fill()
  })
}

const drawMountains = (context: CanvasRenderingContext2D, width: number, height: number): void => {
  const base = height * 0.6
  const peaks: Point[] = [[0, base]]
  for (let index = 0; index <= 8; index++) {
    peaks.push([(index / 8) * width, base - height * (0.12 + hashUnit(index, 4, 2) * 0.16)])
    peaks.push([((index + 0.5) / 8) * width, base - height * (0.04 + hashUnit(index, 5, 2) * 0.05)])
  }
  peaks.push([width, base])
  clayFill(context, peaks, '#3a3f78', 2.5)
  context.save()
  tracePath(context, peaks, true, true)
  context.clip()
  context.fillStyle = 'rgba(235, 240, 255, 0.9)'
  for (let index = 0; index <= 8; index++) {
    const x = (index / 8) * width
    const y = base - height * (0.12 + hashUnit(index, 4, 2) * 0.16)
    clayFill(context, [[x - width * 0.04, y + height * 0.06], [x, y - 4], [x + width * 0.04, y + height * 0.06], [x + width * 0.02, y + height * 0.05], [x, y + height * 0.07], [x - width * 0.02, y + height * 0.05]], 'rgba(235, 240, 255, 0.95)', 0)
  }
  context.restore()
}

const drawHills = (context: CanvasRenderingContext2D, width: number, height: number, top: number, color: string, seed: number): void => {
  const points: Point[] = [[0, height]]
  for (let index = 0; index <= 10; index++) {
    points.push([(index / 10) * width, top + Math.sin(index * 1.3 + seed) * height * 0.025])
  }
  points.push([width, height])
  clayFill(context, points, color, 2.5)
}

const drawTree = (context: CanvasRenderingContext2D, x: number, y: number, size: number, time: number, seed: number): void => {
  context.fillStyle = '#6a4424'
  context.fillRect(x - size * 0.08, y - size * 0.25, size * 0.16, size * 0.3)
  ;[0, 1, 2].forEach((tier) => {
    const top = y - size * (0.55 + tier * 0.38)
    const half = size * (0.55 - tier * 0.13)
    clayFill(context, [[x - half, top + size * 0.42], [x, top - size * 0.12], [x + half, top + size * 0.42]], tier % 2 ? '#2c7a45' : '#24683a', 2)
    clayFill(context, puff(x, top + size * 0.02, half * 0.45, size * 0.06, 4, 0.2), '#f4f8ff', 1.5)
  })
  if (hashUnit(seed, 9, 3) > 0.6) {
    LIGHTS.forEach((color, index) => {
      const on = Math.sin(time * 3 + index * 1.7 + seed) > -0.2
      context.globalAlpha = on ? 1 : 0.3
      context.fillStyle = color
      context.beginPath()
      context.arc(x + Math.sin(index * 2.1) * size * 0.3, y - size * (0.3 + index * 0.2), size * 0.05, 0, TAU)
      context.fill()
    })
    context.globalAlpha = 1
  }
}

const drawHouse = (context: CanvasRenderingContext2D, house: House, ground: number, time: number): void => {
  const { x, width, height, roof, color } = house
  const top = ground - height
  if (house.chimney) {
    const chimneyX = x + width * 0.68
    clayFill(context, [[chimneyX, top - roof * 0.75], [chimneyX + width * 0.12, top - roof * 0.75], [chimneyX + width * 0.12, top - roof * 0.2], [chimneyX, top - roof * 0.2]], '#8a4a3a', 2)
    for (let puffIndex = 0; puffIndex < 4; puffIndex++) {
      const rise = (time * 0.18 + puffIndex * 0.25 + house.seed * 0.13) % 1
      context.globalAlpha = (1 - rise) * 0.45
      context.fillStyle = '#d8dcef'
      context.beginPath()
      context.arc(chimneyX + width * 0.06 + Math.sin(rise * 5 + house.seed) * width * 0.08, top - roof * 0.8 - rise * height * 1.1, width * (0.05 + rise * 0.1), 0, TAU)
      context.fill()
    }
    context.globalAlpha = 1
  }
  clayFill(context, [[x, top], [x + width, top], [x + width, ground], [x, ground]], color, 2.5)
  context.fillStyle = 'rgba(0, 0, 0, 0.12)'
  for (let plank = 1; plank < 5; plank++) {
    context.fillRect(x + 2, top + (height * plank) / 5, width - 4, 1.5)
  }
  clayFill(context, [[x - width * 0.1, top + 2], [x + width / 2, top - roof], [x + width * 1.1, top + 2]], '#7a3a3a', 2.5)
  clayFill(context, [[x - width * 0.14, top + 4], [x + width / 2, top - roof - 5], [x + width * 1.14, top + 4], [x + width * 0.9, top - 2], [x + width / 2, top - roof * 0.72], [x + width * 0.1, top - 2]], '#ffffff', 2)
  for (let index = 0; index < house.windows; index++) {
    const windowX = x + width * (0.2 + index * 0.4)
    const windowY = top + height * 0.25
    const size = width * 0.2
    const flicker = 0.85 + 0.15 * Math.sin(time * 5 + house.seed + index)
    const glow = context.createRadialGradient(windowX + size / 2, windowY + size / 2, 1, windowX + size / 2, windowY + size / 2, size * 1.6)
    glow.addColorStop(0, `rgba(255, 210, 120, ${0.45 * flicker})`)
    glow.addColorStop(1, 'rgba(255, 210, 120, 0)')
    context.fillStyle = glow
    context.fillRect(windowX - size, windowY - size, size * 3, size * 3)
    clayFill(context, [[windowX, windowY], [windowX + size, windowY], [windowX + size, windowY + size], [windowX, windowY + size]], `rgba(255, ${190 + 30 * flicker}, 110, 1)`, 2)
    context.strokeStyle = INK
    context.lineWidth = 1.5
    context.beginPath()
    context.moveTo(windowX + size / 2, windowY)
    context.lineTo(windowX + size / 2, windowY + size)
    context.moveTo(windowX, windowY + size / 2)
    context.lineTo(windowX + size, windowY + size / 2)
    context.stroke()
    clayFill(context, puff(windowX + size / 2, windowY + size + 2, size * 0.62, size * 0.12, 4, 0.2), '#ffffff', 1.5)
  }
}

const drawGarland = (context: CanvasRenderingContext2D, houses: House[], ground: number, time: number): void => {
  for (let index = 0; index < houses.length - 1; index++) {
    const from = houses[index]
    const to = houses[index + 1]
    const fromX = from.x + from.width
    const fromY = ground - from.height + 4
    const toX = to.x
    const toY = ground - to.height + 4
    const sag = Math.abs(toX - fromX) * 0.3 + 12
    context.strokeStyle = '#2a2633'
    context.lineWidth = 1.2
    context.beginPath()
    context.moveTo(fromX, fromY)
    context.quadraticCurveTo((fromX + toX) / 2, Math.max(fromY, toY) + sag, toX, toY)
    context.stroke()
    for (let bulb = 1; bulb < 6; bulb++) {
      const t = bulb / 6
      const bx = (1 - t) * (1 - t) * fromX + 2 * (1 - t) * t * ((fromX + toX) / 2) + t * t * toX
      const by = (1 - t) * (1 - t) * fromY + 2 * (1 - t) * t * (Math.max(fromY, toY) + sag) + t * t * toY
      const color = LIGHTS[(bulb + index) % LIGHTS.length]
      const on = Math.sin(time * 4 + bulb * 1.3 + index) > -0.3
      context.save()
      context.globalAlpha = on ? 1 : 0.35
      context.shadowColor = color
      context.shadowBlur = on ? 8 : 0
      context.fillStyle = color
      context.beginPath()
      context.ellipse(bx, by + 3, 2.4, 3.6, 0, 0, TAU)
      context.fill()
      context.restore()
    }
  }
}

const drawSnow = (context: CanvasRenderingContext2D, width: number, height: number, time: number): void => {
  context.fillStyle = '#ffffff'
  SNOW_LAYERS.forEach((layer, depth) => {
    context.globalAlpha = layer.alpha
    for (let index = 0; index < layer.count; index++) {
      const seedX = hashUnit(index, depth, 11)
      const fall = (time * layer.speed + hashUnit(index, depth, 12) * height) % (height + 20)
      const x = (seedX * width + Math.sin(time * 0.8 + index) * layer.drift + width) % width
      context.beginPath()
      context.arc(x, fall - 10, layer.size, 0, TAU)
      context.fill()
    }
  })
  context.globalAlpha = 1
}

export const startAdventScene = (canvas: HTMLCanvasElement): (() => void) => {
  const context = canvas.getContext('2d')
  if (!context) {
    return () => {}
  }
  let frame = 0
  let width = 0
  let height = 0
  let houses: House[] = []
  const fit = () => {
    const ratio = Math.min(devicePixelRatio, MAX_PIXEL_RATIO)
    width = canvas.clientWidth
    height = canvas.clientHeight
    canvas.width = Math.round(width * ratio)
    canvas.height = Math.round(height * ratio)
    context.setTransform(ratio, 0, 0, ratio, 0, 0)
    houses = housesFor(width, height)
  }
  const observer = new ResizeObserver(fit)
  observer.observe(canvas)
  fit()
  const started = performance.now()
  const draw = (now: number) => {
    frame = requestAnimationFrame(draw)
    const time = (now - started) / 1000
    const ground = height * 0.9
    drawSky(context, width, height, time)
    drawMountains(context, width, height)
    drawHills(context, width, height, height * 0.62, '#dfe8f8', 1)
    for (let index = 0; index < 16; index++) {
      drawTree(context, hashUnit(index, 1, 8) * width, height * (0.66 + hashUnit(index, 2, 8) * 0.06), height * (0.07 + hashUnit(index, 3, 8) * 0.05), time, index)
    }
    drawHills(context, width, height, height * 0.78, '#eef3fc', 3)
    houses.forEach((house) => drawHouse(context, house, ground, time))
    drawGarland(context, houses, ground, time)
    drawHills(context, width, height, ground - 4, '#ffffff', 5)
    drawSnow(context, width, height, time)
  }
  frame = requestAnimationFrame(draw)
  return () => {
    cancelAnimationFrame(frame)
    observer.disconnect()
  }
}
