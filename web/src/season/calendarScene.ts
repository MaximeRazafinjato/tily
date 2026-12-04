import { releaseCanvas, startCanvasLoop } from '../ambiance/canvasLoop'
import { drawPaperSnow, paintPaperVillage } from '../ambiance/paperScenes'

const FPS = 20
const MAX_RATIO = 1.5

export const startCalendarScene = (canvas: HTMLCanvasElement): (() => void) => {
  let village: HTMLCanvasElement | null = null
  const stop = startCanvasLoop(canvas, {
    maxRatio: MAX_RATIO,
    fps: () => FPS,
    resize: ({ width, height, ratio }) => {
      releaseCanvas(village)
      village = document.createElement('canvas')
      village.width = Math.max(1, Math.round(width * ratio))
      village.height = Math.max(1, Math.round(height * ratio))
      const target = village.getContext('2d')
      if (target) {
        target.setTransform(ratio, 0, 0, ratio, 0, 0)
        paintPaperVillage(target, width, height)
      }
    },
    draw: (context, { width, height }, _dt, time) => {
      if (village) {
        context.drawImage(village, 0, 0, width, height)
      }
      drawPaperSnow(context, width, height, time, Math.round(width / 30))
    },
  })
  return () => {
    stop()
    releaseCanvas(village)
  }
}
