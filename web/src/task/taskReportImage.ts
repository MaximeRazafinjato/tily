import type { TaskReport } from '../model/taskReport'
import { StatusLevel, useHostStore } from '../store/hostStore'

const WIDTH = 1000
const HEIGHT = 560
const BACKGROUND = '#1d2b24'
const ACCENT = '#ffc93c'
const INK = '#f4f1e8'
const MUTED = '#b9c4bd'

const stats = (report: TaskReport): { value: string; label: string }[] => [
  { value: report.duration, label: 'de la tâche à la fusion' },
  { value: String(report.turns), label: report.turns > 1 ? 'tours de Claude' : 'tour de Claude' },
  { value: String(report.files), label: report.files > 1 ? 'fichiers touchés' : 'fichier touché' },
  { value: String(report.remarks), label: report.remarks > 1 ? 'remarques de revue' : 'remarque de revue' },
]

const drawReport = (report: TaskReport): HTMLCanvasElement => {
  const canvas = document.createElement('canvas')
  canvas.width = WIDTH
  canvas.height = HEIGHT
  const context = canvas.getContext('2d')
  if (!context) {
    return canvas
  }
  context.fillStyle = BACKGROUND
  context.fillRect(0, 0, WIDTH, HEIGHT)
  context.fillStyle = ACCENT
  context.font = '800 30px system-ui, sans-serif'
  context.fillText(`Tâche bouclée${report.reference ? ` · ${report.reference}` : ''}`, 56, 80)
  context.fillStyle = INK
  context.font = '700 40px system-ui, sans-serif'
  context.fillText(report.title.length > 42 ? `${report.title.slice(0, 41)}…` : report.title, 56, 140)
  stats(report).forEach((stat, index) => {
    const x = 56 + (index % 2) * 460
    const y = 230 + Math.floor(index / 2) * 140
    context.fillStyle = ACCENT
    context.font = '900 64px system-ui, sans-serif'
    context.fillText(stat.value, x, y + 50)
    context.fillStyle = MUTED
    context.font = '500 24px system-ui, sans-serif'
    context.fillText(stat.label, x, y + 92)
  })
  context.fillStyle = MUTED
  context.font = '400 20px system-ui, sans-serif'
  context.fillText(`+${report.added} −${report.removed} lignes · Tily`, 56, HEIGHT - 40)
  return canvas
}

export const copyTaskReport = async (report: TaskReport): Promise<void> => {
  try {
    const canvas = drawReport(report)
    const blob = await new Promise<Blob | null>((resolve) => canvas.toBlob(resolve, 'image/png'))
    canvas.width = 0
    if (!blob) {
      throw new Error('image')
    }
    await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })])
    useHostStore.getState().setStatus('Bilan de la tâche copié en image dans le presse-papiers.')
  } catch {
    useHostStore.getState().setStatus('Impossible de copier le bilan de la tâche dans le presse-papiers.', StatusLevel.Warning)
  }
}
