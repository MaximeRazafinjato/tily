import { useBatchStore } from '../batch/batchActions'
import { batchStates, wavesOf } from '../model/batches'
import type { Batch } from '../model/session'
import type { TaskEntry } from '../model/tasks'

const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'

const statusOf = (batch: Batch, entries: TaskEntry[]): string => {
  if (batch.tasks.length === 0) {
    return 'Claude découpe le besoin…'
  }
  const waves = Math.max(...wavesOf(batch.tasks))
  const started = batch.tasks.filter((task) => task.started).length
  const states = batchStates(batch, entries)
  const ready = batch.tasks.filter((task) => task.after.length > 0 && states.get(task.id)?.startable).length
  return `${batch.tasks.length} tâches · ${waves} vague${waves > 1 ? 's' : ''}${started > 0 ? ` · ${started} démarrée${started > 1 ? 's' : ''}` : ' · à relire'}${ready > 0 ? ` · ${ready} prête${ready > 1 ? 's' : ''} à démarrer` : ''}`
}

export function BatchList({ batches, entries }: { batches: Batch[]; entries: TaskEntry[] }) {
  if (batches.length === 0) {
    return null
  }
  return (
    <div data-batches="" className="mb-[8px]">
      <div className="px-[14px] py-[4px] text-[11px] font-semibold text-tily-muted uppercase">Lots {batches.length}</div>
      {batches.map((batch) => (
        <div key={batch.id} data-batch-row={batch.id} className="flex h-[34px] items-center gap-[10px] px-[14px] text-[12px] hover:bg-tily-green-hover">
          <span className="min-w-0 flex-1 truncate text-tily-ink">{batch.title}</span>
          <span className="shrink-0 text-[11px] text-tily-muted">{statusOf(batch, entries)}</span>
          <button type="button" className={ACTION} onClick={() => useBatchStore.getState().select(batch.id)}>
            Ouvrir
          </button>
        </div>
      ))}
    </div>
  )
}
