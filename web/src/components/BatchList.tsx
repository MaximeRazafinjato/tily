import { useBatchStore } from '../batch/batchActions'
import { wavesOf } from '../model/batches'
import type { Batch } from '../model/session'

const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'

const statusOf = (batch: Batch): string => {
  if (batch.tasks.length === 0) {
    return 'Claude découpe le besoin…'
  }
  const waves = Math.max(...wavesOf(batch.tasks))
  const started = batch.tasks.filter((task) => task.started).length
  return `${batch.tasks.length} tâches · ${waves} vague${waves > 1 ? 's' : ''}${started > 0 ? ` · ${started} démarrée${started > 1 ? 's' : ''}` : ' · à relire'}`
}

export function BatchList({ batches }: { batches: Batch[] }) {
  if (batches.length === 0) {
    return null
  }
  return (
    <div data-batches="" className="mb-[8px]">
      <div className="px-[14px] py-[4px] text-[11px] font-semibold text-tily-muted uppercase">Lots {batches.length}</div>
      {batches.map((batch) => (
        <div key={batch.id} data-batch-row={batch.id} className="flex h-[34px] items-center gap-[10px] px-[14px] text-[12px] hover:bg-tily-green-hover">
          <span className="min-w-0 flex-1 truncate text-tily-ink">{batch.title}</span>
          <span className="shrink-0 text-[11px] text-tily-muted">{statusOf(batch)}</span>
          <button type="button" className={ACTION} onClick={() => useBatchStore.getState().select(batch.id)}>
            Ouvrir
          </button>
        </div>
      ))}
    </div>
  )
}
