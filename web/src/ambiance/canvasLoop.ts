import type { AmbiancePerformance } from '../bridge/appearanceMessages'
import { shouldRender } from './renderPacing'

const MAX_STEP_S = 0.1
const FRAME_TOLERANCE_MS = 2

export interface CanvasSize {
  width: number
  height: number
  ratio: number
}

export interface CanvasLoopOptions {
  maxRatio: number
  fps: () => number
  performance?: () => AmbiancePerformance | undefined
  scale?: () => number
  resize?: (size: CanvasSize) => void
  draw: (context: CanvasRenderingContext2D, size: CanvasSize, dt: number, time: number) => void
}

export const releaseCanvas = (canvas: HTMLCanvasElement | null | undefined): void => {
  if (canvas) {
    canvas.width = 0
    canvas.height = 0
  }
}

export const startCanvasLoop = (canvas: HTMLCanvasElement, options: CanvasLoopOptions): (() => void) => {
  const context = canvas.getContext('2d')
  if (!context) {
    return () => {}
  }
  const size: CanvasSize = { width: 0, height: 0, ratio: 1 }
  const fit = () => {
    const ratio = Math.min(devicePixelRatio, options.maxRatio) * (options.scale?.() ?? 1)
    const width = canvas.clientWidth
    const height = canvas.clientHeight
    if (width === size.width && height === size.height && ratio === size.ratio) {
      return
    }
    Object.assign(size, { width, height, ratio })
    canvas.width = Math.max(1, Math.round(width * ratio))
    canvas.height = Math.max(1, Math.round(height * ratio))
    context.setTransform(ratio, 0, 0, ratio, 0, 0)
    options.resize?.(size)
  }
  const observer = new ResizeObserver(fit)
  observer.observe(canvas)
  fit()
  const started = performance.now()
  let previous = started - 1000
  let frame = 0
  const tick = (now: number) => {
    frame = requestAnimationFrame(tick)
    const pacing = options.performance?.()
    if (document.hidden || now - previous < 1000 / options.fps() - FRAME_TOLERANCE_MS || (pacing && !shouldRender(pacing, now, previous))) {
      return
    }
    const dt = Math.min(MAX_STEP_S, (now - previous) / 1000)
    previous = now
    options.draw(context, size, dt, (now - started) / 1000)
  }
  frame = requestAnimationFrame(tick)
  return () => {
    cancelAnimationFrame(frame)
    observer.disconnect()
    releaseCanvas(canvas)
  }
}
