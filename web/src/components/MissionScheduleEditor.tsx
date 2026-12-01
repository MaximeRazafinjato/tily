import { useState } from 'react'
import { changeRecurrence } from '../atelier/missionRuns'
import { recurrenceDraftOf, recurrenceOf, type RecurrenceDraft } from '../model/missions'
import type { WorkspaceMission } from '../model/session'
import { MissionRecurrenceFields } from './MissionRecurrenceFields'

interface MissionScheduleEditorProps {
  missionId: string
  mission: WorkspaceMission
  onClose: () => void
}

const BUTTON = 'cursor-pointer rounded border px-[10px] py-[3px] text-[12px]'

export function MissionScheduleEditor({ missionId, mission, onClose }: MissionScheduleEditorProps) {
  const [draft, setDraft] = useState<RecurrenceDraft>(() => recurrenceDraftOf(mission.recurrence))
  const handleChange = (patch: Partial<RecurrenceDraft>) => setDraft((current) => ({ ...current, ...patch }))
  const handleSave = () => {
    changeRecurrence(missionId, recurrenceOf(draft))
    onClose()
  }
  return (
    <div data-mission-schedule="" className="flex shrink-0 flex-wrap items-center gap-3 border-b border-tily-line bg-tily-paper px-3 py-2">
      <span className="text-[12px] text-tily-muted">Relancer la mission</span>
      <MissionRecurrenceFields value={draft} onChange={handleChange} />
      <span className="flex-1" />
      <button type="button" className={`${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`} onClick={onClose}>
        Annuler
      </button>
      <button type="button" className={`${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`} onClick={handleSave}>
        Enregistrer
      </button>
    </div>
  )
}
