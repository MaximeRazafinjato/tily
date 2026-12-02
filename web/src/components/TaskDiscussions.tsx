import { useEffect, useState } from 'react'
import type { MergeRequest } from '../bridge/forgeMessages'
import { discussionsKey, loadTaskDiscussions, useDiscussionsStore } from '../task/taskDiscussions'
import { DiscussionItem } from './DiscussionItem'

interface TaskDiscussionsProps {
  path: string
  mergeRequest: MergeRequest
  claudePane: string
}

const REFRESH_MS = 60_000
const SECTION = 'text-[11px] font-semibold text-tily-muted uppercase'

export function TaskDiscussions({ path, mergeRequest, claudePane }: TaskDiscussionsProps) {
  const discussions = useDiscussionsStore((state) => state.byKey[discussionsKey(path, mergeRequest.number)])
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let alive = true
    const refresh = () => loadTaskDiscussions(path, mergeRequest.number).then(() => alive && setError(null), (failure: Error) => alive && setError(failure.message))
    void refresh()
    const timer = window.setInterval(() => void refresh(), REFRESH_MS)
    return () => {
      alive = false
      window.clearInterval(timer)
    }
  }, [path, mergeRequest.number])

  const open = (discussions ?? []).filter((discussion) => !discussion.resolved)
  if (!error && open.length === 0) {
    return null
  }
  return (
    <div data-task-discussions="">
      <div className={SECTION}>Discussions ouvertes {open.length > 0 ? open.length : ''}</div>
      {error && <p className="mt-1 text-[12px] text-tily-error">{error}</p>}
      <ul className="mt-1 flex flex-col gap-[6px]">
        {open.map((discussion) => (
          <DiscussionItem key={discussion.id} path={path} mergeRequest={mergeRequest} discussion={discussion} claudePane={claudePane} />
        ))}
      </ul>
    </div>
  )
}
