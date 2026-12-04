import { useEffect, useState } from 'react'
import type { MergeRequest } from '../bridge/forgeMessages'
import type { WorkspaceTask } from '../model/session'
import { taskReportOf } from '../model/taskReport'
import { useTurnsStore } from '../task/agentTurns'
import { loadReviewStatus } from '../task/taskGreenLight'
import { copyTaskReport } from '../task/taskReportImage'

interface TaskReportCardProps {
  path: string
  task: WorkspaceTask
  mergeRequest: MergeRequest
}

const SMALL = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[11px] text-tily-ink hover:bg-tily-green-hover'

export function TaskReportCard({ path, task, mergeRequest }: TaskReportCardProps) {
  const turns = useTurnsStore((state) => state.byPath[path])
  const [remarks, setRemarks] = useState(0)

  useEffect(() => {
    let alive = true
    loadReviewStatus(path).then(
      (status) => alive && setRemarks(status.sent),
      () => undefined,
    )
    return () => {
      alive = false
    }
  }, [path])

  const report = taskReportOf(task.title, mergeRequest.reference, task.createdAtUtc, Date.parse(mergeRequest.updatedAt), turns ?? [], remarks)
  const handleCopy = () => void copyTaskReport(report)
  const items = [
    { value: report.duration, label: 'durée' },
    { value: report.turns, label: report.turns > 1 ? 'tours' : 'tour' },
    { value: report.files, label: report.files > 1 ? 'fichiers' : 'fichier' },
    { value: report.remarks, label: report.remarks > 1 ? 'remarques' : 'remarque' },
  ]
  return (
    <div data-task-report="" className="rounded border border-tily-green px-2 py-[8px]">
      <div className="flex items-center gap-2">
        <span className="flex-1 text-[12px] font-semibold text-tily-green-deep">Tâche bouclée · {mergeRequest.reference}</span>
        <button type="button" className={SMALL} data-tip="Copie la carte en image, comme le bilan de l’année" onClick={handleCopy}>
          Copier l’image
        </button>
      </div>
      <div className="mt-[6px] grid grid-cols-4 gap-2">
        {items.map((item) => (
          <div key={item.label} className="flex flex-col">
            <span className="text-[16px] font-bold text-tily-ink">{item.value}</span>
            <span className="text-[11px] text-tily-muted">{item.label}</span>
          </div>
        ))}
      </div>
    </div>
  )
}
