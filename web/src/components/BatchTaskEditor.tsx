import { useState, type ChangeEvent, type KeyboardEvent } from 'react'
import { removeBatchTask, saveBatchTask } from '../batch/batchActions'
import { parseZones } from '../model/batches'
import type { Batch, BatchTask } from '../model/session'
import { TASK_BRIEF_MAX, TASK_TITLE_MAX } from '../model/tasks'

const FIELD = 'w-full rounded border border-tily-line bg-tily-paper px-2 py-1 text-[12px] text-tily-ink outline-none focus:border-tily-green'
const BUTTON = 'shrink-0 cursor-pointer rounded border px-[8px] py-[2px] text-[12px] disabled:cursor-default disabled:opacity-50'

interface BatchTaskEditorProps {
  batch: Batch
  task?: BatchTask
  onClose: () => void
}

export function BatchTaskEditor({ batch, task, onClose }: BatchTaskEditorProps) {
  const [title, setTitle] = useState(task?.title ?? '')
  const [brief, setBrief] = useState(task?.brief ?? '')
  const [zones, setZones] = useState(task?.zones.join(', ') ?? '')
  const [after, setAfter] = useState<string[]>(task?.after ?? [])
  const [error, setError] = useState<string | null>(null)
  const index = task ? batch.tasks.findIndex((candidate) => candidate.id === task.id) : batch.tasks.length
  const earlier = batch.tasks.slice(0, index)

  const handleSave = () => {
    const parsed = parseZones(zones)
    if (!title.trim() || !brief.trim()) {
      setError('Donnez un titre et un brief à la tâche.')
      return
    }
    if ('error' in parsed) {
      setError(parsed.error)
      return
    }
    saveBatchTask(batch.id, task?.id ?? null, { title, brief, zones: parsed.zones, after })
    onClose()
  }

  const handleRemove = () => {
    if (task) {
      removeBatchTask(batch.id, task.id)
    }
    onClose()
  }

  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === 'Escape') {
      onClose()
    } else if (event.key === 'Enter' && event.ctrlKey) {
      handleSave()
    } else {
      return
    }
    event.preventDefault()
    event.stopPropagation()
  }

  const handleTitleChange = (event: ChangeEvent<HTMLInputElement>) => setTitle(event.target.value)
  const handleBriefChange = (event: ChangeEvent<HTMLTextAreaElement>) => setBrief(event.target.value)
  const handleZonesChange = (event: ChangeEvent<HTMLInputElement>) => setZones(event.target.value)
  const handleAfterChange = (event: ChangeEvent<HTMLInputElement>) => {
    const { value, checked } = event.target
    setAfter((current) => (checked ? [...current, value] : current.filter((id) => id !== value)))
  }

  return (
    <div data-batch-editor={task?.id ?? 'nouvelle'} className="flex flex-col gap-2 rounded border border-tily-green px-2 py-[6px]" onKeyDown={handleKeyDown}>
      <input className={FIELD} aria-label="Titre de la tâche" placeholder="Titre" maxLength={TASK_TITLE_MAX} value={title} autoFocus onChange={handleTitleChange} />
      <textarea className={`${FIELD} resize-y`} aria-label="Brief de la tâche" placeholder="Brief autonome : ce que Claude doit faire et comment vérifier" rows={4} maxLength={TASK_BRIEF_MAX} value={brief} onChange={handleBriefChange} />
      <input className={`${FIELD} font-mono`} aria-label="Zones touchées" placeholder="Zones touchées, séparées par des virgules" value={zones} onChange={handleZonesChange} />
      {earlier.length > 0 && (
        <fieldset className="flex flex-col gap-[2px]">
          <legend className="text-[11px] text-tily-muted">Après</legend>
          {earlier.map((candidate) => (
            <label key={candidate.id} className="flex items-center gap-[6px] text-[12px] text-tily-ink">
              <input type="checkbox" value={candidate.id} checked={after.includes(candidate.id)} onChange={handleAfterChange} />
              <span className="truncate">{candidate.title}</span>
            </label>
          ))}
        </fieldset>
      )}
      {error && <p className="text-[11px] text-tily-error">{error}</p>}
      <div className="flex items-center gap-2">
        {task && (
          <button type="button" className={`${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`} disabled={batch.tasks.length <= 1} data-tip="Les tâches qui la suivaient reprennent ses dépendances" onClick={handleRemove}>
            Retirer du lot
          </button>
        )}
        <span className="flex-1" />
        <button type="button" className={`${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`} data-tip="Échap" onClick={onClose}>
          Annuler
        </button>
        <button type="button" className={`${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`} data-tip="Ctrl+Entrée" onClick={handleSave}>
          Enregistrer
        </button>
      </div>
    </div>
  )
}
