import { drawPaperSnow, paintPaperVillage } from '../ambiance/paperScenes'

const FPS = 20
const MAX_RATIO = 1.5

export const startCalendarScene = (canvas: HTMLCanvasElement): (() => void) => {
  const context = canvas.getContext('2d')
  if (!context) {
    return () => {}
  }
  let frame = 0
  let width = 0
  let height = 0
  let village: HTMLCanvasElement | null = null
  const fit = () => {
    const ratio = Math.min(devicePixelRatio, MAX_RATIO)
    width = canvas.clientWidth
    height = canvas.clientHeight
    canvas.width = Math.max(1, Math.round(width * ratio))
    canvas.height = Math.max(1, Math.round(height * ratio))
    context.setTransform(ratio, 0, 0, ratio, 0, 0)
    village = document.createElement('canvas')
    village.width = canvas.width
    village.height = canvas.height
    const target = village.getContext('2d')
    if (target) {
      target.setTransform(ratio, 0, 0, ratio, 0, 0)
      paintPaperVillage(target, width, height)
    }
  }
  const observer = new ResizeObserver(fit)
  observer.observe(canvas)
  fit()
  const started = performance.now()
  let previous = 0
  const draw = (now: number) => {
    frame = requestAnimationFrame(draw)
    if (now - previous < 1000 / FPS || !village) {
      return
    }
    previous = now
    context.drawImage(village, 0, 0, width, height)
    drawPaperSnow(context, width, height, (now - started) / 1000, Math.round(width / 30))
  }
  frame = requestAnimationFrame(draw)
  return () => {
    cancelAnimationFrame(frame)
    observer.disconnect()
  }
}
