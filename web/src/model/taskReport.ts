import type { AgentTurn } from '../bridge/turnsMessages'

export interface TaskReport {
  title: string
  reference: string | null
  duration: string
  turns: number
  files: number
  added: number
  removed: number
  remarks: number
}

const HOUR_MS = 3_600_000
const DAY_MS = 24 * HOUR_MS

export const durationLabel = (milliseconds: number): string => {
  if (milliseconds < HOUR_MS) {
    return `${Math.max(1, Math.round(milliseconds / 60_000))} min`
  }
  if (milliseconds < DAY_MS) {
    return `${Math.round(milliseconds / HOUR_MS)} h`
  }
  const days = Math.round(milliseconds / DAY_MS)
  return `${days} jour${days > 1 ? 's' : ''}`
}

export const taskReportOf = (title: string, reference: string | null, createdAtUtc: string, endedAt: number, turns: AgentTurn[], remarks: number): TaskReport => {
  const kept = turns.filter((turn) => turn.endedAtUtc && !turn.undone)
  const files = new Set(kept.flatMap((turn) => turn.files.map((file) => file.path)))
  return {
    title,
    reference,
    duration: durationLabel(Math.max(0, endedAt - Date.parse(createdAtUtc))),
    turns: kept.length,
    files: files.size,
    added: kept.reduce((sum, turn) => sum + turn.files.reduce((total, file) => total + file.added, 0), 0),
    removed: kept.reduce((sum, turn) => sum + turn.files.reduce((total, file) => total + file.removed, 0), 0),
    remarks,
  }
}
