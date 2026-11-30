import { AmbianceGradientType } from '../bridge/appearanceMessages'
import { drawClayParts, hashUnit, INK, puff, ring, roundedBox, star, TAU, tracePath, type ClayPart, type Point } from '../companions/cosmetics/clayShapes'
import { drawGarland, drawHills, drawHouse, drawMountains, drawSky, drawSnow, drawTree, housesFor, type House } from '../season/adventScene'
import { shouldRender, type AmbianceReader } from './renderPacing'

const WINTER_SCENES = new Set<string>([AmbianceGradientType.Cheminee, AmbianceGradientType.Village, AmbianceGradientType.AuroreSapins])
const STATUS_BAR_PX = 24
const STONES = ['#9a8a86', '#a8968e', '#8a7a78', '#b4a296', '#94847e']
const BULBS = ['#ff5a5a', '#ffd84a', '#5ad87a', '#5ab4ff', '#c77dff']
const WALKER_COLORS = [150, 20, 210, 280, 45, 330]

export interface FireOpening {
  x1: number
  x2: number
  y: number
}

let fireOpening: FireOpening | null = null

export const isWinterScene = (type: string): boolean => WINTER_SCENES.has(type)

export const fireplaceOpening = (): FireOpening | null => fireOpening

const sharpRect = (context: CanvasRenderingContext2D, x: number, y: number, width: number, height: number, radius: number, fill: string): void => {
  context.beginPath()
  context.roundRect(x, y, width, height, radius)
  context.fillStyle = fill
  context.fill()
  context.strokeStyle = INK
  context.lineWidth = 3
  context.stroke()
}

const drawEmbers = (context: CanvasRenderingContext2D, embers: Ember[], time: number, dt: number, centerX: number, spread: number, y: number): void => {
  if (Math.random() < dt * 10) {
    embers.push({ x: centerX + (Math.random() - 0.5) * spread * 0.4, y, vx: (Math.random() - 0.5) * 30, vy: -60 - Math.random() * 90, life: 1 })
  }
  for (let index = embers.length - 1; index >= 0; index--) {
    const ember = embers[index]
    ember.life -= dt * 0.7
    ember.x += (ember.vx + Math.sin(time * 4 + index) * 20) * dt
    ember.y += ember.vy * dt
    if (ember.life <= 0) {
      embers.splice(index, 1)
      continue
    }
    context.globalAlpha = ember.life
    context.fillStyle = ember.life > 0.5 ? '#ffd84a' : '#ff7a30'
    context.fillRect(ember.x - 1.5, ember.y - 1.5, 3, 3)
  }
  context.globalAlpha = 1
}

interface Ember {
  x: number
  y: number
  vx: number
  vy: number
  life: number
}

const drawFlames = (context: CanvasRenderingContext2D, x: number, y: number, size: number, time: number): void => {
  const layers: [string, number, number][] = [
    ['#ff5a20', 1, 0],
    ['#ff9a20', 0.72, 1.7],
    ['#ffd84a', 0.46, 3.1],
    ['#fff6c8', 0.22, 4.4],
  ]
  layers.forEach(([color, scale, phase], layer) => {
    const points: Point[] = []
    const tongues = 5
    for (let index = 0; index <= tongues * 2; index++) {
      const t = index / (tongues * 2)
      const px = (t - 0.5) * size * 1.6 * scale
      const tip = index % 2 === 1
      const flicker = Math.sin(time * (7 + layer) + index * 1.9 + phase) * 0.18 + Math.sin(time * 13 + index) * 0.08
      const height = tip ? size * scale * (1.1 + flicker + Math.sin(t * Math.PI) * 0.7) : size * scale * 0.25
      points.push([x + px + Math.sin(time * 5 + index) * size * 0.04, y - height])
    }
    points.push([x + size * 0.8 * scale, y], [x - size * 0.8 * scale, y])
    tracePath(context, points, true, true)
    context.fillStyle = color
    context.fill()
    if (layer === 0) {
      context.strokeStyle = INK
      context.lineWidth = 2.5
      context.stroke()
    }
  })
}

const drawFireplace = (context: CanvasRenderingContext2D, width: number, height: number, time: number, embers: Ember[], dt: number, animated: boolean): void => {
  const floorTop = height - STATUS_BAR_PX - height * 0.06
  const centerX = width / 2
  const outerWidth = Math.min(width * 0.42, 560)
  const outerHeight = Math.min(height * 0.42, 340)
  const top = floorTop - outerHeight
  const openingWidth = outerWidth * 0.56
  const openingHeight = outerHeight * 0.58
  const logSize = openingWidth * 0.1
  if (animated) {
    const flicker = 0.82 + Math.sin(time * 9) * 0.08 + Math.sin(time * 23) * 0.05
    const light = context.createRadialGradient(centerX, floorTop - openingHeight * 0.4, 10, centerX, floorTop - openingHeight * 0.4, Math.max(width, height) * 0.7)
    light.addColorStop(0, `rgba(255, 170, 80, ${0.22 * flicker})`)
    light.addColorStop(1, 'rgba(0, 0, 0, 0)')
    context.fillStyle = light
    context.fillRect(0, 0, width, height)
    drawFlames(context, centerX, floorTop - logSize * 1.1, openingWidth * 0.3 * flicker, time)
    drawEmbers(context, embers, time, dt, centerX, openingWidth, floorTop - logSize * 1.5)
    return
  }
  const wall = context.createLinearGradient(0, 0, 0, height)
  wall.addColorStop(0, '#3a1f2a')
  wall.addColorStop(1, '#5a2e32')
  context.fillStyle = wall
  context.fillRect(0, 0, width, height)
  context.fillStyle = 'rgba(255, 220, 180, 0.04)'
  for (let stripe = 0; stripe < width; stripe += 56) {
    context.fillRect(stripe, 0, 22, height)
  }
  const floor = context.createLinearGradient(0, floorTop, 0, height)
  floor.addColorStop(0, '#6a4424')
  floor.addColorStop(1, '#4a2e18')
  context.fillStyle = floor
  context.fillRect(0, floorTop, width, height - floorTop)
  context.strokeStyle = 'rgba(0, 0, 0, 0.25)'
  context.lineWidth = 1.5
  for (let plank = 0; plank < width; plank += 90) {
    context.beginPath()
    context.moveTo(plank, floorTop)
    context.lineTo(plank - 30, height)
    context.stroke()
  }
  const stoneRows = 7
  const rowHeight = outerHeight / stoneRows
  sharpRect(context, centerX - outerWidth / 2, top, outerWidth, floorTop - top, 8, '#5a5464')
  for (let row = 0; row < stoneRows; row++) {
    const y = top + row * rowHeight
    const offset = row % 2 ? rowHeight * 0.7 : 0
    for (let column = -1; column < outerWidth / (rowHeight * 1.4) + 1; column++) {
      const x0 = centerX - outerWidth / 2 + column * rowHeight * 1.4 + offset
      const x1 = Math.min(centerX + outerWidth / 2 - 3, x0 + rowHeight * 1.3)
      const left = Math.max(centerX - outerWidth / 2 + 3, x0)
      if (x1 - left < 6) {
        continue
      }
      context.fillStyle = STONES[Math.floor(hashUnit(row, column, 4) * STONES.length)]
      context.beginPath()
      context.roundRect(left, y + 3, x1 - left, rowHeight - 5, 6)
      context.fill()
      context.strokeStyle = 'rgba(26, 21, 48, 0.55)'
      context.lineWidth = 1.5
      context.stroke()
    }
  }
  const openingLeft = centerX - openingWidth / 2
  const openingTop = floorTop - openingHeight
  const hearth = context.createRadialGradient(centerX, floorTop - 10, 5, centerX, floorTop - openingHeight * 0.5, openingWidth * 0.8)
  hearth.addColorStop(0, '#ff8a30')
  hearth.addColorStop(0.35, '#7a2a18')
  hearth.addColorStop(1, '#1a0e12')
  const archRadius = openingWidth / 2
  context.beginPath()
  context.moveTo(openingLeft, floorTop)
  context.lineTo(openingLeft, openingTop + archRadius * 0.6)
  context.ellipse(centerX, openingTop + archRadius * 0.6, archRadius, archRadius * 0.6, 0, Math.PI, 0)
  context.lineTo(openingLeft + openingWidth, floorTop)
  context.closePath()
  context.fillStyle = hearth
  context.fill()
  context.strokeStyle = INK
  context.lineWidth = 3
  context.stroke()
  sharpRect(context, openingLeft - 10, floorTop - 8, openingWidth + 20, 12, 3, '#4a4454')
  fireOpening = { x1: openingLeft + openingWidth * 0.12, x2: openingLeft + openingWidth * 0.88, y: Math.min(floorTop, height - STATUS_BAR_PX) }
  drawClayParts(
    context,
    [
      { points: roundedBox(-3.2, -0.5, 3.2, 0.5, 0.45), fill: '#7a4a2a' },
      { points: ring(3.0, 0, 0.42, 0.5, 10), fill: '#c28a52' },
      { points: roundedBox(-2.6, -1.3, 2.4, -0.4, 0.4), fill: '#6a3e22' },
    ].map((part): ClayPart => ({ ...part, points: part.points.map(([px, py]): Point => [centerX + px * logSize, floorTop - logSize * 0.7 + py * logSize]) })),
    time,
    1,
  )
  const mantelY = top - 4
  sharpRect(context, centerX - outerWidth * 0.6, mantelY - 24, outerWidth * 1.2, 24, 5, '#8a5430')
  context.fillStyle = 'rgba(255, 255, 255, 0.12)'
  context.fillRect(centerX - outerWidth * 0.6 + 4, mantelY - 21, outerWidth * 1.2 - 8, 4)
  const garland: Point[] = []
  for (let index = 0; index <= 16; index++) {
    garland.push([centerX - outerWidth * 0.58 + (index / 16) * outerWidth * 1.16, mantelY + Math.sin((index / 16) * Math.PI * 3) * 10 + 6])
  }
  context.lineCap = 'round'
  context.strokeStyle = INK
  context.lineWidth = 15
  tracePath(context, garland, true, false)
  context.stroke()
  context.strokeStyle = '#2c7a45'
  context.lineWidth = 11
  tracePath(context, garland, true, false)
  context.stroke()
  garland.forEach(([x, y], index) => {
    if (index % 2) {
      return
    }
    const on = index % 4 !== 2
    context.save()
    context.shadowColor = BULBS[index % BULBS.length]
    context.shadowBlur = on ? 8 : 0
    context.fillStyle = BULBS[index % BULBS.length]
    context.globalAlpha = on ? 1 : 0.4
    context.beginPath()
    context.arc(x, y + 5, 3.5, 0, TAU)
    context.fill()
    context.restore()
  })
  ;[-0.38, -0.12, 0.14, 0.4].forEach((share, index) => {
    const x = centerX + share * outerWidth
    const sway = (index % 2 ? 1 : -1) * 0.04
    const sock: ClayPart[] = [
      { points: [[-0.5, 0], [0.4, 0], [0.42, 1.3], [0.95, 1.55], [0.95, 1.95], [0.3, 2.0], [-0.5, 1.55]], fill: index % 2 ? '#3fae5a' : '#e0404a' },
      { points: roundedBox(-0.62, -0.35, 0.55, 0.25, 0.12), fill: '#ffffff' },
      { points: star(-0.05, 0.9, 0.22), fill: '#ffd84a', lineScale: 0.5 },
    ]
    context.save()
    context.translate(x, mantelY + 4)
    context.rotate(sway)
    drawClayParts(context, sock, time, 24)
    context.restore()
  })
}

interface Walker {
  x: number
  speed: number
  hue: number
  size: number
  phase: number
}

const drawWalker = (context: CanvasRenderingContext2D, walker: Walker, ground: number, time: number): void => {
  const bob = Math.abs(Math.sin(time * 6 + walker.phase))
  const parts: ClayPart[] = [
    { points: puff(0, -1, 1, 0.95 - bob * 0.06, 8, 0.02), fill: `hsl(${walker.hue}, 80%, 64%)` },
    { points: roundedBox(-0.95, -0.55, 0.95, -0.3, 0.12), fill: '#e0404a' },
    { points: [[0.5 * Math.sign(walker.speed), -0.45], [0.95 * Math.sign(walker.speed), 0.1 + Math.sin(time * 8) * 0.1], [0.62 * Math.sign(walker.speed), 0.15], [0.3 * Math.sign(walker.speed), -0.35]], fill: '#e0404a', lineScale: 0.6 },
    { points: ring(-0.3 + Math.sign(walker.speed) * 0.25, -1.15, 0.08, 0.13, 8), fill: INK, noLine: true },
    { points: ring(0.3 + Math.sign(walker.speed) * 0.25, -1.15, 0.08, 0.13, 8), fill: INK, noLine: true },
    { points: [[-0.7, -1.7], [0.1, -2.45], [0.7, -1.7]], fill: `hsl(${(walker.hue + 160) % 360}, 70%, 55%)` },
    { points: ring(0.1, -2.5, 0.16, 0.16, 8), fill: '#ffffff', lineScale: 0.6 },
  ]
  context.save()
  context.translate(walker.x, ground - bob * walker.size * 0.35)
  drawClayParts(context, parts, time, walker.size)
  context.restore()
}

const drawLamp = (context: CanvasRenderingContext2D, x: number, ground: number, size: number, time: number): void => {
  const glow = context.createRadialGradient(x, ground - size * 4.2, 2, x, ground - size * 4.2, size * 3)
  glow.addColorStop(0, `rgba(255, 220, 140, ${0.55 + Math.sin(time * 3 + x) * 0.05})`)
  glow.addColorStop(1, 'rgba(255, 220, 140, 0)')
  context.fillStyle = glow
  context.fillRect(x - size * 3, ground - size * 7.2, size * 6, size * 6)
  drawClayParts(context, [
    { points: roundedBox(x - size * 0.12, ground - size * 4, x + size * 0.12, ground, 0.1), fill: '#2a2633' },
    { points: roundedBox(x - size * 0.45, ground - size * 4.8, x + size * 0.45, ground - size * 3.8, 0.1), fill: '#ffe8a0' },
    { points: puff(x, ground - size * 4.95, size * 0.6, size * 0.2, 4, 0.2), fill: '#ffffff' },
  ], time, 1)
}

const AURORA_SCALE = 0.25
const AURORA_HORIZON = 0.66

const drawAuroraBack = (context: CanvasRenderingContext2D, width: number, height: number): void => {
  const sky = context.createLinearGradient(0, 0, 0, height)
  sky.addColorStop(0, '#050818')
  sky.addColorStop(0.6, '#0f1a3a')
  sky.addColorStop(1, '#1a2a4a')
  context.fillStyle = sky
  context.fillRect(0, 0, width, height)
  context.fillStyle = '#ffffff'
  for (let index = 0; index < 120; index++) {
    context.globalAlpha = 0.3 + 0.7 * hashUnit(index, 4, 2)
    context.fillRect(hashUnit(index, 2, 2) * width, hashUnit(index, 3, 2) * height * 0.6, 1.4, 1.4)
  }
  context.globalAlpha = 1
}

const drawCurtains = (context: CanvasRenderingContext2D, width: number, height: number, time: number): void => {
  context.clearRect(0, 0, width, height)
  ;[
    ['90, 255, 170', 0.0, 0.42],
    ['120, 200, 255', 1.7, 0.26],
    ['200, 110, 255', 3.4, 0.22],
  ].forEach(([rgb, phase, alpha]) => {
    for (let column = 0; column < width; column += 1) {
      const wave = Math.sin((column / width) * 5 + time * 0.3 + Number(phase)) * 0.5 + Math.sin((column / width) * 11 - time * 0.5) * 0.25
      const top = height * (0.12 + 0.08 * wave)
      const length = height * (0.28 + 0.1 * Math.sin((column / width) * 16 + time * 0.7 + Number(phase)))
      const gradient = context.createLinearGradient(0, top, 0, top + length)
      gradient.addColorStop(0, `rgba(${rgb}, 0)`)
      gradient.addColorStop(0.75, `rgba(${rgb}, ${Number(alpha) * 0.45 * (0.8 + 0.2 * Math.sin(column * 0.44 + time * 1.3))})`)
      gradient.addColorStop(1, `rgba(${rgb}, 0)`)
      context.fillStyle = gradient
      context.fillRect(column - 1, top, 3, length)
    }
  })
}

const drawAuroraFront = (context: CanvasRenderingContext2D, width: number, height: number): void => {
  const horizon = height * AURORA_HORIZON
  const forest = (): void => {
    for (let index = 0; index < 22; index++) {
      drawTree(context, (index / 22) * width + hashUnit(index, 1, 5) * (width / 22), horizon - 2, height * (0.08 + hashUnit(index, 2, 6) * 0.07), 0, index + 40)
    }
  }
  forest()
  const dusk = context.createLinearGradient(0, horizon - height * 0.2, 0, horizon)
  dusk.addColorStop(0, 'rgba(10, 20, 45, 0)')
  dusk.addColorStop(1, 'rgba(10, 20, 45, 0.45)')
  context.fillStyle = dusk
  context.fillRect(0, horizon - height * 0.2, width, height * 0.2)
  context.fillStyle = 'rgba(20, 38, 64, 0.55)'
  context.fillRect(0, horizon, width, height - horizon)
  context.save()
  context.beginPath()
  context.rect(0, horizon, width, height - horizon)
  context.clip()
  context.translate(0, horizon * 2)
  context.scale(1, -1)
  forest()
  context.restore()
  context.fillStyle = 'rgba(16, 32, 56, 0.6)'
  context.fillRect(0, horizon, width, height - horizon)
  context.strokeStyle = 'rgba(220, 240, 255, 0.22)'
  context.lineWidth = 1.2
  context.lineCap = 'round'
  for (let crack = 0; crack < 14; crack++) {
    const x = hashUnit(crack, 1, 7) * width
    const y = horizon + 12 + hashUnit(crack, 2, 7) * (height - horizon - 40)
    const length = 30 + hashUnit(crack, 3, 7) * 90
    context.beginPath()
    context.moveTo(x, y)
    context.lineTo(x + length * 0.5, y + 3)
    context.lineTo(x + length, y + 1)
    context.stroke()
  }
  drawHills(context, width, height, height - STATUS_BAR_PX - height * 0.03, '#eef4fd', 7, 0)
}

const SCENE_FPS = 24
const AURORA_FPS = 12

interface SceneLayers {
  type: string
  back: HTMLCanvasElement
  front: HTMLCanvasElement | null
}

const layerCanvas = (width: number, height: number, ratio: number, paint: (context: CanvasRenderingContext2D) => void): HTMLCanvasElement => {
  const canvas = document.createElement('canvas')
  canvas.width = Math.max(1, Math.round(width * ratio))
  canvas.height = Math.max(1, Math.round(height * ratio))
  const context = canvas.getContext('2d')
  if (context) {
    context.setTransform(ratio, 0, 0, ratio, 0, 0)
    paint(context)
  }
  return canvas
}

const villageGround = (height: number): number => height - STATUS_BAR_PX - height * 0.05

const paintVillage = (context: CanvasRenderingContext2D, width: number, height: number, houses: House[]): void => {
  const ground = villageGround(height)
  drawSky(context, width, height, 0)
  drawMountains(context, width, height)
  drawHills(context, width, height, height * 0.6, '#dfe8f8', 1, 0)
  for (let index = 0; index < 14; index++) {
    drawTree(context, hashUnit(index, 1, 8) * width, height * (0.64 + hashUnit(index, 2, 8) * 0.05), height * (0.06 + hashUnit(index, 3, 8) * 0.04), 0, index)
  }
  houses.forEach((house) => drawHouse(context, house, ground - height * 0.07, 0))
  drawGarland(context, houses, ground - height * 0.07, 0)
  drawHills(context, width, height, ground - height * 0.065, '#eef4fd', 4, 0)
  for (let lamp = 0; lamp < 5; lamp++) {
    drawLamp(context, (lamp + 0.5) * (width / 5), ground, 13, 0)
  }
}

export const startWinterScene = (canvas: HTMLCanvasElement, read: AmbianceReader): (() => void) => {
  const context = canvas.getContext('2d')
  if (!context) {
    return () => {}
  }
  let frame = 0
  let width = 0
  let height = 0
  let ratio = 1
  let houses: House[] = []
  let walkers: Walker[] = []
  let layers: SceneLayers | null = null
  const embers: Ember[] = []
  const aurora = document.createElement('canvas')
  const auroraContext = aurora.getContext('2d')
  let auroraAt = -Infinity
  const fit = () => {
    ratio = Math.min(devicePixelRatio, 1.5) * Math.max(0.5, read().performance.shaderQuality / 100)
    width = canvas.clientWidth
    height = canvas.clientHeight
    canvas.width = Math.max(1, Math.round(width * ratio))
    canvas.height = Math.max(1, Math.round(height * ratio))
    context.setTransform(ratio, 0, 0, ratio, 0, 0)
    houses = housesFor(width, height)
    walkers = Array.from({ length: 6 }, (_, index) => ({ x: hashUnit(index, 1, 9) * width, speed: (hashUnit(index, 2, 9) > 0.5 ? 1 : -1) * (22 + hashUnit(index, 3, 9) * 26), hue: WALKER_COLORS[index], size: 14 + hashUnit(index, 4, 9) * 6, phase: index * 1.3 }))
    aurora.width = Math.max(1, Math.round(width * AURORA_SCALE))
    aurora.height = Math.max(1, Math.round(height * AURORA_HORIZON * AURORA_SCALE))
    layers = null
    auroraAt = -Infinity
  }
  const layersFor = (type: string): SceneLayers => {
    if (layers?.type === type) {
      return layers
    }
    const paint = (draw: (target: CanvasRenderingContext2D) => void) => layerCanvas(width, height, ratio, draw)
    if (type === AmbianceGradientType.Cheminee) {
      layers = { type, back: paint((target) => drawFireplace(target, width, height, 0, embers, 0, false)), front: null }
    } else if (type === AmbianceGradientType.Village) {
      layers = { type, back: paint((target) => paintVillage(target, width, height, houses)), front: null }
    } else {
      layers = { type, back: paint((target) => drawAuroraBack(target, width, height)), front: paint((target) => drawAuroraFront(target, width, height)) }
    }
    return layers
  }
  const observer = new ResizeObserver(fit)
  observer.observe(canvas)
  fit()
  const started = performance.now()
  let previous = started
  const draw = (now: number) => {
    frame = requestAnimationFrame(draw)
    const settings = read()
    if (!shouldRender(settings.performance, now, previous) || now - previous < 1000 / SCENE_FPS - 2) {
      return
    }
    const dt = Math.min(0.1, (now - previous) / 1000)
    previous = now
    const time = (now - started) / 1000
    const type = settings.gradient.type
    if (type !== AmbianceGradientType.Cheminee) {
      fireOpening = null
    }
    const scene = layersFor(type)
    context.drawImage(scene.back, 0, 0, width, height)
    if (type === AmbianceGradientType.Cheminee) {
      drawFireplace(context, width, height, time, embers, dt, true)
      return
    }
    if (type === AmbianceGradientType.Village) {
      const ground = villageGround(height)
      walkers.forEach((walker) => {
        walker.x += walker.speed * dt
        if (walker.x < -40) {
          walker.x = width + 40
        }
        if (walker.x > width + 40) {
          walker.x = -40
        }
        drawWalker(context, walker, ground + 2, time)
      })
      drawSnow(context, width, height, time)
      return
    }
    if (auroraContext && now - auroraAt > 1000 / AURORA_FPS) {
      auroraAt = now
      auroraContext.setTransform(1, 0, 0, 1, 0, 0)
      drawCurtains(auroraContext, aurora.width, aurora.height, time)
    }
    const horizon = height * AURORA_HORIZON
    context.drawImage(aurora, 0, 0, width, horizon)
    context.save()
    context.globalAlpha = 0.35
    context.translate(0, horizon * 2)
    context.scale(1, -1)
    context.drawImage(aurora, 0, 0, width, horizon)
    context.restore()
    if (scene.front) {
      context.drawImage(scene.front, 0, 0, width, height)
    }
    drawSnow(context, width, height, time)
  }
  frame = requestAnimationFrame(draw)
  return () => {
    cancelAnimationFrame(frame)
    observer.disconnect()
    fireOpening = null
  }
}
