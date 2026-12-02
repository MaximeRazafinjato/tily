import type { QueuedTask } from '../model/session'
import { removeQueuedTask, startQueuedTaskNow } from '../task/taskQueue'

interface TaskQueueListProps {
  queue: QueuedTask[]
  atWork: number
  limit: number
}

const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'

export function TaskQueueList({ queue, atWork, limit }: TaskQueueListProps) {
  if (queue.length === 0) {
    return null
  }
  return (
    <div data-task-queue="" className="mb-[8px]">
      <div className="px-[14px] py-[4px] text-[11px] font-semibold text-tily-muted uppercase">
        En file {queue.length} <span className="font-normal normal-case">· agents au travail {atWork}/{limit}</span>
      </div>
      {queue.map((queued, index) => (
        <div key={queued.id} data-queued-task={queued.id} className="flex h-[34px] items-center gap-[10px] px-[14px] text-[12px] hover:bg-tily-green-hover">
          <span className="w-[16px] shrink-0 text-center text-tily-muted">{index + 1}</span>
          <span className="min-w-0 flex-1 truncate text-tily-ink">
            {queued.title}
            {queued.error && (
              <span className="ml-2 text-[11px] text-tily-error" data-tip={queued.error}>
                non démarrée : {queued.error}
              </span>
            )}
          </span>
          <span className="max-w-[220px] shrink truncate font-mono text-[11px] text-tily-muted">{queued.branch}</span>
          <button type="button" className={ACTION} data-tip={queued.error ? 'Réessayer de la démarrer maintenant' : 'Démarrer sans attendre qu’un agent se libère'} onClick={() => startQueuedTaskNow(queued.id)}>
            {queued.error ? 'Réessayer' : 'Démarrer maintenant'}
          </button>
          <button type="button" className={ACTION} onClick={() => removeQueuedTask(queued.id)}>
            Retirer
          </button>
        </div>
      ))}
    </div>
  )
}
