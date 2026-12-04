import { AmbianceGradientType } from '../bridge/appearanceMessages'
import { drawPaperAurora, drawPaperSnow, hashUnit, paintPaperAuroraBack, paintPaperAuroraFront, paintPaperVillage, villageGround } from './paperScenes'
import { releaseCanvas, startCanvasLoop, type CanvasSize } from './canvasLoop'
import type { AmbianceReader } from './renderPacing'

const WINTER_SCENES = new Set<string>([AmbianceGradientType.Village, AmbianceGradientType.AuroreSapins])
const SCENE_FPS = 24
const MAX_RATIO = 1.5
const WALKER_HUES = [150, 20, 210, 280, 45, 330]
const WALKER_SHADOW = 'rgba(6, 10, 22, 0.35)'
const EYE_OFFSETS = [-0.3, 0.3]
const SCARVES = ['#c8453b', '#e9b44c', '#f3eee3', '#3d7a5c']

interface Walker {
  x: number
  speed: number
  color: string
  size: number
  phase: number
  scarf: string
}

interface SceneLayers {
  type: string
  back: HTMLCanvasElement
  front: HTMLCanvasElement | null
}


export const isWinterScene = (type: string): boolean => WINTER_SCENES.has(type)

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
  context.fillStyle = WALKER_SHADOW
  context.beginPath()
  context.ellipse(walker.x, ground - walker.size * 0.08, walker.size * 0.9, walker.size * 0.22, 0, 0, Math.PI * 2)
  context.fill()
  context.fillStyle = walker.color
  context.beginPath()
  context.ellipse(walker.x, y, walker.size, walker.size * 0.92, 0, 0, Math.PI * 2)
  context.fill()
  context.fillStyle = walker.scarf
  context.fillRect(walker.x - walker.size * 0.95, y + walker.size * 0.2, walker.size * 1.9, walker.size * 0.28)
  context.fillRect(walker.x - side * walker.size * 0.7, y + walker.size * 0.3, walker.size * 0.28, walker.size * 0.6)
  context.restore()
  context.fillStyle = '#1a1530'
  EYE_OFFSETS.forEach((offset) => {
    context.beginPath()
    context.ellipse(walker.x + (offset + side * 0.25) * walker.size, y - walker.size * 0.15, walker.size * 0.09, walker.size * 0.14, 0, 0, Math.PI * 2)
    context.fill()
  })
}

export const startWinterScene = (canvas: HTMLCanvasElement, read: AmbianceReader): (() => void) => {
  let walkers: Walker[] = []
  let layers: SceneLayers | null = null
  const dropLayers = () => {
    releaseCanvas(layers?.back)
    releaseCanvas(layers?.front)
    layers = null
  }
  const layersFor = (type: string, { width, height, ratio }: CanvasSize): SceneLayers => {
    if (layers?.type === type) {
      return layers
    }
    dropLayers()
    const paint = (draw: (target: CanvasRenderingContext2D) => void) => layerCanvas(width, height, ratio, draw)
    if (type === AmbianceGradientType.Village) {
      layers = { type, back: paint((target) => paintPaperVillage(target, width, height)), front: null }
    } else {
      layers = { type, back: paint((target) => paintPaperAuroraBack(target, width, height)), front: paint((target) => paintPaperAuroraFront(target, width, height)) }
    }
    return layers
  }
  const stop = startCanvasLoop(canvas, {
    maxRatio: MAX_RATIO,
    fps: () => SCENE_FPS,
    performance: () => read().performance,
    scale: () => Math.max(0.5, read().performance.shaderQuality / 100),
    resize: ({ width, height }) => {
      walkers = Array.from({ length: 5 }, (_, index) => ({ x: hashUnit(index, 1) * width, speed: (hashUnit(index, 2) > 0.5 ? 1 : -1) * (20 + hashUnit(index, 3) * 24), color: `hsl(${WALKER_HUES[index]}, 55%, 45%)`, size: Math.max(7, height * 0.018), phase: index * 1.3, scarf: SCARVES[index % SCARVES.length] }))
      dropLayers()
    },
    draw: (context, size, dt, time) => {
      const { width, height } = size
      const type = read().gradient.type
      const scene = layersFor(type, size)
      context.drawImage(scene.back, 0, 0, width, height)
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
    },
  })
  return () => {
    stop()
    dropLayers()
  }
}
