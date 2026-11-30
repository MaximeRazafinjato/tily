import { AmbianceGradientType } from '../bridge/appearanceMessages'
import { drawPaperAurora, drawPaperFire, drawPaperSnow, fireplaceGeometry, hashUnit, paintPaperAuroraBack, paintPaperAuroraFront, paintPaperFireplace, paintPaperVillage, villageGround } from './paperScenes'
import { shouldRender, type AmbianceReader } from './renderPacing'

const WINTER_SCENES = new Set<string>([AmbianceGradientType.Cheminee, AmbianceGradientType.Village, AmbianceGradientType.AuroreSapins])
const SCENE_FPS = 24
const STATUS_BAR_PX = 24
const MAX_RATIO = 1.5
const WALKER_HUES = [150, 20, 210, 280, 45, 330]
const SCARVES = ['#c8453b', '#e9b44c', '#f3eee3', '#3d7a5c']

export interface FireOpening {
  x1: number
  x2: number
  y: number
}

interface Walker {
  x: number
  speed: number
  hue: number
  size: number
  phase: number
  scarf: string
}

interface SceneLayers {
  type: string
  back: HTMLCanvasElement
  front: HTMLCanvasElement | null
}

let fireOpening: FireOpening | null = null

export const isWinterScene = (type: string): boolean => WINTER_SCENES.has(type)

export const fireplaceOpening = (): FireOpening | null => fireOpening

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

const drawWalker = (context: CanvasRenderingContext2D, walker: Walker, ground: number, time: number): void => {
  const bob = Math.abs(Math.sin(time * 6 + walker.phase)) * walker.size * 0.25
  const side = Math.sign(walker.speed)
  const y = ground - walker.size - bob
  context.save()
  context.shadowColor = 'rgba(6, 10, 22, 0.45)'
  context.shadowBlur = 5
  context.shadowOffsetY = 3
  context.fillStyle = `hsl(${walker.hue}, 55%, 45%)`
  context.beginPath()
  context.ellipse(walker.x, y, walker.size, walker.size * 0.92, 0, 0, Math.PI * 2)
  context.fill()
  context.fillStyle = walker.scarf
  context.fillRect(walker.x - walker.size * 0.95, y + walker.size * 0.2, walker.size * 1.9, walker.size * 0.28)
  context.fillRect(walker.x - side * walker.size * 0.7, y + walker.size * 0.3, walker.size * 0.28, walker.size * 0.6)
  context.restore()
  context.fillStyle = '#1a1530'
  ;[-0.3, 0.3].forEach((offset) => {
    context.beginPath()
    context.ellipse(walker.x + (offset + side * 0.25) * walker.size, y - walker.size * 0.15, walker.size * 0.09, walker.size * 0.14, 0, 0, Math.PI * 2)
    context.fill()
  })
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
  let walkers: Walker[] = []
  let layers: SceneLayers | null = null
  const fit = () => {
    ratio = Math.min(devicePixelRatio, MAX_RATIO) * Math.max(0.5, read().performance.shaderQuality / 100)
    width = canvas.clientWidth
    height = canvas.clientHeight
    canvas.width = Math.max(1, Math.round(width * ratio))
    canvas.height = Math.max(1, Math.round(height * ratio))
    context.setTransform(ratio, 0, 0, ratio, 0, 0)
    walkers = Array.from({ length: 5 }, (_, index) => ({ x: hashUnit(index, 1) * width, speed: (hashUnit(index, 2) > 0.5 ? 1 : -1) * (20 + hashUnit(index, 3) * 24), hue: WALKER_HUES[index], size: Math.max(7, height * 0.018), phase: index * 1.3, scarf: SCARVES[index % SCARVES.length] }))
    layers = null
  }
  const layersFor = (type: string): SceneLayers => {
    if (layers?.type === type) {
      return layers
    }
    const paint = (draw: (target: CanvasRenderingContext2D) => void) => layerCanvas(width, height, ratio, draw)
    if (type === AmbianceGradientType.Cheminee) {
      layers = { type, back: paint((target) => paintPaperFireplace(target, width, height)), front: null }
    } else if (type === AmbianceGradientType.Village) {
      layers = { type, back: paint((target) => paintPaperVillage(target, width, height)), front: null }
    } else {
      layers = { type, back: paint((target) => paintPaperAuroraBack(target, width, height)), front: paint((target) => paintPaperAuroraFront(target, width, height)) }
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
    const scene = layersFor(type)
    context.drawImage(scene.back, 0, 0, width, height)
    if (type === AmbianceGradientType.Cheminee) {
      const { centerX, opening, floor } = fireplaceGeometry(width, height)
      fireOpening = { x1: centerX - opening * 0.6, x2: centerX + opening * 0.6, y: Math.max(floor, height - STATUS_BAR_PX) }
      drawPaperFire(context, width, height, time)
      return
    }
    fireOpening = null
    if (type === AmbianceGradientType.Village) {
      const ground = villageGround(height)
      walkers.forEach((walker) => {
        walker.x += walker.speed * dt
        walker.x = walker.x < -40 ? width + 40 : walker.x > width + 40 ? -40 : walker.x
        drawWalker(context, walker, ground + height * 0.03, time)
      })
      drawPaperSnow(context, width, height, time, Math.round(width / 40))
      return
    }
    drawPaperAurora(context, width, height, time)
    if (scene.front) {
      context.drawImage(scene.front, 0, 0, width, height)
    }
    drawPaperSnow(context, width, height, time, Math.round(width / 50))
  }
  frame = requestAnimationFrame(draw)
  return () => {
    cancelAnimationFrame(frame)
    observer.disconnect()
    fireOpening = null
  }
}
