import { useEffect, useState } from 'react'
import { MergeRequestState, type MergeRequest } from '../bridge/forgeMessages'
import type { ReviewStatus } from '../bridge/reviewMessages'
import type { TaskStep } from '../model/session'
import { autoMergeBlocker, greenLightItems, greenLightSummary, LightKey, LightState } from '../model/greenLight'
import { useReviewStore } from '../store/reviewStore'
import { reviewTask } from '../task/atelierActions'
import { checksKey, useChecksStore } from '../task/taskChecks'
import { discussionsKey, useDiscussionsStore } from '../task/taskDiscussions'
import { loadReviewStatus } from '../task/taskGreenLight'
import { TaskAutoMerge } from './TaskAutoMerge'

interface TaskGreenLightProps {
  path: string
  branch: string
  workspaceId: string
  agentPane?: string
  mergeRequest?: MergeRequest
  steps: TaskStep[]
}

const REFRESH_MS = 60_000
const MARKS: Record<LightState, { mark: string; className: string }> = {
  [LightState.Ok]: { mark: '✓', className: 'text-tily-green-deep' },
  [LightState.Wait]: { mark: '●', className: 'text-tily-muted' },
  [LightState.Ko]: { mark: '✗', className: 'text-tily-error' },
}

export function TaskGreenLight({ path, branch, workspaceId, agentPane, mergeRequest, steps }: TaskGreenLightProps) {
  const [review, setReview] = useState<ReviewStatus | null>(null)
  const reviewOpen = useReviewStore((state) => state.open)
  const checks = useChecksStore((state) => (mergeRequest ? state.byKey[checksKey(path, mergeRequest.number)] : undefined))

  useEffect(() => {
    if (reviewOpen) {
      return
    }
    let alive = true
    const refresh = () => loadReviewStatus(path).then((status) => alive && setReview(status), () => undefined)
    void refresh()
    const timer = window.setInterval(() => void refresh(), REFRESH_MS)
    return () => {
      alive = false
      window.clearInterval(timer)
    }
  }, [path, reviewOpen])

  const discussions = useDiscussionsStore((state) => (mergeRequest ? state.byKey[discussionsKey(path, mergeRequest.number)] : undefined))
  const items = greenLightItems(review, mergeRequest, checks ?? null, steps, discussions)
  const summary = greenLightSummary(items)
  const handleReview = () => reviewTask(workspaceId, agentPane)

  return (
    <div data-green-light={summary.state} className="rounded border border-tily-line px-2 py-[6px]">
      <div className={`text-[12px] font-semibold ${MARKS[summary.state].className}`}>
        {MARKS[summary.state].mark} {summary.text}
      </div>
      <div className="mt-1 flex flex-wrap gap-x-3 gap-y-[2px]">
        {items.map((item) => {
          const mark = MARKS[item.state]
          const content = (
            <>
              <span className={mark.className}>{mark.mark}</span> {item.label}
            </>
          )
          return item.key === LightKey.Review ? (
            <button key={item.key} type="button" data-light={item.key} className="cursor-pointer text-[11px] text-tily-ink-soft hover:text-tily-ink hover:underline" data-tip="Relire la branche" onClick={handleReview}>
              {content}
            </button>
          ) : (
            <span key={item.key} data-light={item.key} className="text-[11px] text-tily-ink-soft">
              {content}
            </span>
          )
        })}
      </div>
      {mergeRequest?.state === MergeRequestState.Open && <TaskAutoMerge key={`${path}#${mergeRequest.number}`} path={path} branch={branch} mergeRequest={mergeRequest} blocker={autoMergeBlocker(items)} />}
    </div>
  )
}
