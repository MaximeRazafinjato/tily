import { useState } from 'react'
import type { DoneTask } from '../model/session'
import { openTaskMergeRequest } from '../task/atelierActions'
import { forgetDoneTask, resumeDoneTask } from '../task/taskArchive'

const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'
const SHOWN = 5

const dateOf = (iso: string): string => new Date(iso).toLocaleDateString('fr-FR', { day: 'numeric', month: 'short' })

const detailsOf = (task: DoneTask): string =>
  [
    task.mergeRequest ? `${task.mergeRequest} ${task.merged ? 'fusionnée' : 'non fusionnée'}` : 'sans MR',
    ...(task.issue ? [`#${task.issue}`] : []),
    ...(task.steps > 0 ? [`${task.stepsDone}/${task.steps} étapes`] : []),
    `terminée le ${dateOf(task.finishedAtUtc)}`,
  ].join(' · ')

function DoneTaskRow({ task }: { task: DoneTask }) {
  const handleResume = () => void resumeDoneTask(task.id)
  const handleOpenMergeRequest = () => task.mergeRequestUrl && openTaskMergeRequest(task.mergeRequestUrl)
  const handleForget = () => forgetDoneTask(task.id)
  return (
    <div data-done-task={task.title} className="flex min-h-[34px] items-center gap-[10px] px-[14px] py-[3px] text-[12px] hover:bg-tily-green-hover">
      <span className="flex min-w-0 flex-1 flex-col">
        <span className="truncate text-tily-ink" data-tip={task.brief || undefined}>
          {task.title}
        </span>
        <span className="truncate text-[11px] text-tily-muted">{detailsOf(task)}</span>
      </span>
      {task.conversation && (
        <button type="button" className={ACTION} data-tip={`Relance Claude sur cette conversation, dans ${task.repository}`} onClick={handleResume}>
          Reprendre la conversation
        </button>
      )}
      {task.mergeRequestUrl && (
        <button type="button" className={ACTION} onClick={handleOpenMergeRequest}>
          Ouvrir la MR
        </button>
      )}
      <button type="button" className={ACTION} data-tip="Retire la tâche de cette liste" onClick={handleForget}>
        Oublier
      </button>
    </div>
  )
}

export function DoneTaskList({ tasks }: { tasks: DoneTask[] }) {
  const [all, setAll] = useState(false)
  if (tasks.length === 0) {
    return null
  }
  const shown = all ? tasks : tasks.slice(0, SHOWN)
  const handleToggle = () => setAll(!all)
  return (
    <div data-done-tasks="" className="mt-[8px]">
      <div className="px-[14px] py-[4px] text-[11px] font-semibold text-tily-muted uppercase">Terminées {tasks.length}</div>
      {shown.map((task) => (
        <DoneTaskRow key={task.id} task={task} />
      ))}
      {tasks.length > SHOWN && (
        <button type="button" className="mx-[14px] mt-[4px] cursor-pointer text-[11px] text-tily-muted hover:text-tily-ink" onClick={handleToggle}>
          {all ? 'Afficher moins' : `Tout afficher (${tasks.length})`}
        </button>
      )}
    </div>
  )
}
