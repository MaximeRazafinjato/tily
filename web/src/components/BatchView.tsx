import { useState, type ChangeEvent } from 'react'
import { changeBatchAutonomy, changeBatchAutoContinue, removeBatch, startBatchWave, startReadyBatchTasks, useBatchStore } from '../batch/batchActions'
import { continueBatches } from '../batch/batchContinuation'
import { tryBatchTogether } from '../batch/batchTrial'
import { MIN_TRIAL_BRANCHES, trialBranches } from '../model/batchTrial'
import { batchStates, MAX_BATCH_TASKS, overlapsOf, readyTasksOf, wavesOf, type BatchTaskState } from '../model/batches'
import { MissionAutonomy, type Batch, type BatchTask } from '../model/session'
import { TASK_STATUS_LABELS, type TaskEntry } from '../model/tasks'
import { BatchTaskEditor } from './BatchTaskEditor'
import { BatchTrialReport } from './BatchTrialReport'

const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'
const SMALL = 'shrink-0 cursor-pointer rounded px-[4px] text-[11px] text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink'
const NEW_TASK = 'nouvelle'
const PRIMARY = 'shrink-0 cursor-pointer rounded border border-tily-green px-[10px] py-[3px] text-[12px] text-tily-green-deep hover:bg-tily-green-soft'

interface BatchViewProps {
  batch: Batch
  entries: TaskEntry[]
}

function TaskProgress({ batch, task, state, ready }: { batch: Batch; task: BatchTask; state: BatchTaskState; ready: boolean }) {
  if (task.started) {
    return <span className="shrink-0 text-[10px] text-tily-green-deep">{state.status ? TASK_STATUS_LABELS[state.status] : 'en file'}</span>
  }
  if (ready) {
    const from = batch.tasks.find((candidate) => candidate.branch === state.base)?.title
    return (
      <button type="button" className={PRIMARY} data-tip={from ? `Partira de la branche de « ${from} »` : 'Partira de la base'} onClick={() => startReadyBatchTasks(batch.id, [{ taskId: task.id, base: state.base }])}>
        Démarrer
      </button>
    )
  }
  return null
}

export function BatchView({ batch, entries }: BatchViewProps) {
  const waves = wavesOf(batch.tasks)
  const overlaps = overlapsOf(batch.tasks, waves)
  const states = batchStates(batch, entries)
  const count = batch.tasks.length > 0 ? Math.max(...waves) : 0
  const titleOf = (id: string) => batch.tasks.find((task) => task.id === id)?.title ?? '?'
  const begun = batch.tasks.some((task) => task.started)
  const ready = readyTasksOf(batch, entries)
  const isReady = (id: string) => ready.some((entry) => entry.taskId === id)
  const [editing, setEditing] = useState<string | null>(null)
  const handleEditorClose = () => setEditing(null)
  const handleAddTask = () => setEditing(NEW_TASK)
  const trialCount = trialBranches(batch, entries).length
  const handleTry = () => void tryBatchTogether(batch.id, entries)
  const handleAutonomy = (event: ChangeEvent<HTMLSelectElement>) => changeBatchAutonomy(batch.id, event.target.value as MissionAutonomy)
  const handleAutoContinue = (event: ChangeEvent<HTMLInputElement>) => {
    changeBatchAutoContinue(batch.id, event.target.checked)
    continueBatches()
  }

  return (
    <div data-batch={batch.id} className="flex flex-col gap-3 px-[14px] py-[10px]">
      <div className="flex items-center gap-2">
        <button type="button" className={ACTION} onClick={() => useBatchStore.getState().select(null)}>
          ← Atelier
        </button>
        <span className="min-w-0 flex-1 truncate text-[13px] font-semibold text-tily-ink">Lot · {batch.title}</span>
        {!begun && batch.tasks.length > 0 && (
          <button type="button" className={PRIMARY} data-tip="Les tâches sans dépendance passent dans la file et démarrent selon la limite d’agents" onClick={() => startBatchWave(batch.id)}>
            Démarrer la vague 1
          </button>
        )}
        {ready.length > 0 && (
          <button type="button" className={PRIMARY} data-tip="Les tâches dont les dépendances sont prêtes passent dans la file" onClick={() => startReadyBatchTasks(batch.id, ready)}>
            Démarrer les prêtes ({ready.length})
          </button>
        )}
        {trialCount >= MIN_TRIAL_BRANCHES && (
          <button type="button" className={ACTION} data-tip="Réunit les branches prêtes dans un worktree d’essai, signale les conflits et fait construire et tester l’ensemble par Claude" onClick={handleTry}>
            {batch.trial?.results.length ? 'Refaire l’essai' : 'Essayer ensemble'} ({trialCount})
          </button>
        )}
        <button type="button" className={ACTION} data-tip="Retire le lot de l’Atelier ; les tâches déjà démarrées restent" onClick={() => removeBatch(batch.id)}>
          Supprimer le lot
        </button>
      </div>
      <p className="text-[12px] whitespace-pre-wrap text-tily-ink-soft">Besoin : {batch.need}</p>
      {batch.tasks.some((task) => task.after.length > 0) && (
        <label className="flex items-center gap-2 self-start text-[12px] text-tily-ink" data-tip="Dès que ses dépendances sont prêtes, une tâche passe dans la file sans attendre « Démarrer », selon la limite d’agents">
          <input type="checkbox" data-auto-continue="" checked={batch.autoContinue ?? false} onChange={handleAutoContinue} />
          Démarrer la suite sans me demander
        </label>
      )}
      {batch.tasks.length > 0 && (
        <label className="flex items-center gap-2 self-start text-[12px] text-tily-ink" data-tip="Niveau d’autonomie donné au Claude de chaque tâche du lot à son démarrage">
          Autonomie des tâches
          <select data-batch-autonomy="" className="rounded border border-tily-line bg-tily-paper px-2 py-[2px] text-[12px] text-tily-ink" value={batch.autonomy ?? MissionAutonomy.All} onChange={handleAutonomy}>
            <option value={MissionAutonomy.All}>Tout, commandes comprises</option>
            <option value={MissionAutonomy.Edits}>Modifications sans demander</option>
            <option value={MissionAutonomy.Ask}>Tout sur demande</option>
          </select>
        </label>
      )}
      <BatchTrialReport batch={batch} />
      {batch.tasks.length === 0 && <p className="text-[12px] text-tily-muted">Le planificateur lit le code et prépare le lot, dans l’onglet « Planificateur » du workspace où il a été lancé.</p>}
      {Array.from({ length: count }, (_, waveIndex) => waveIndex + 1).map((wave) => (
        <div key={wave} data-wave={wave}>
          <div className="text-[11px] font-semibold text-tily-muted uppercase">Vague {wave}</div>
          <div className="mt-1 grid grid-cols-[repeat(auto-fill,minmax(260px,1fr))] gap-2">
            {batch.tasks.map((task, index) => {
              const state = states.get(task.id)
              if (waves[index] !== wave || !state) {
                return null
              }
              if (editing === task.id) {
                return <BatchTaskEditor key={task.id} batch={batch} task={task} onClose={handleEditorClose} />
              }
              return (
                <div key={task.id} data-batch-task={task.title} data-startable={isReady(task.id) ? '' : undefined} className="rounded border border-tily-line px-2 py-[6px]">
                  {task.after.length > 0 && <div className="text-[11px] text-tily-muted">↳ après {task.after.map((id) => `« ${titleOf(id)} »`).join(', ')}</div>}
                  <div className="flex items-baseline gap-2">
                    <span className="min-w-0 flex-1 text-[12px] font-semibold text-tily-ink">{task.title}</span>
                    {!task.started && (
                      <button type="button" className={SMALL} data-tip="Modifier le titre, le brief, les zones ou les dépendances" onClick={() => setEditing(task.id)}>
                        Modifier
                      </button>
                    )}
                    <TaskProgress batch={batch} task={task} state={state} ready={isReady(task.id)} />
                  </div>
                  <p className="mt-1 line-clamp-3 text-[11px] text-tily-ink-soft" data-tip={task.brief}>
                    {task.brief}
                  </p>
                  {task.zones.length > 0 && <p className="mt-1 truncate font-mono text-[10px] text-tily-muted">{task.zones.join(' · ')}</p>}
                  {!task.started && begun && state.waiting.length > 0 && <p className="mt-1 text-[11px] text-tily-muted">Attend {state.waiting.map((title) => `« ${title} »`).join(', ')}</p>}
                  {overlaps.get(task.id)?.map((overlap) => (
                    <p key={`${overlap.title}-${overlap.zone}`} className="mt-1 text-[11px] text-tily-warning">
                      ⚠ chevauche « {overlap.title} » ({overlap.zone})
                    </p>
                  ))}
                </div>
              )
            })}
          </div>
        </div>
      ))}
      {editing === NEW_TASK && <BatchTaskEditor batch={batch} onClose={handleEditorClose} />}
      {editing !== NEW_TASK && batch.tasks.length > 0 && batch.tasks.length < MAX_BATCH_TASKS && (
        <button type="button" className={`${ACTION} self-start`} data-tip="Ajoute une tâche à la fin du lot ; elle peut suivre n’importe quelle tâche existante" onClick={handleAddTask}>
          Ajouter une tâche
        </button>
      )}
    </div>
  )
}
