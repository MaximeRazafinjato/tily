import type { TaskStep } from '../model/session'
import { markTaskStep } from '../task/taskSteps'

interface TaskStepsProps {
  workspaceId: string
  steps: TaskStep[]
}

const SECTION = 'text-[11px] font-semibold text-tily-muted uppercase'

export function TaskSteps({ workspaceId, steps }: TaskStepsProps) {
  if (steps.length === 0) {
    return null
  }
  const done = steps.filter((step) => step.done).length
  return (
    <div data-task-steps="">
      <div className={SECTION} data-tip="Le plan validé de Claude ; Claude coche chaque étape terminée (tily_task_step), vous pouvez aussi les cocher">
        Étapes {done}/{steps.length}
      </div>
      <ul className="mt-1 flex flex-col gap-[3px]">
        {steps.map((step, index) => (
          <li key={index}>
            <label className="flex cursor-pointer items-start gap-2 text-[12px]">
              <input type="checkbox" className="mt-[3px] accent-tily-green" checked={step.done} onChange={(event) => markTaskStep(workspaceId, index, event.target.checked)} />
              <span className={step.done ? 'text-tily-muted line-through' : 'text-tily-ink'}>
                {index + 1}. {step.text}
              </span>
            </label>
          </li>
        ))}
      </ul>
    </div>
  )
}
