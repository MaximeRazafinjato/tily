import { useEffect, useState } from 'react'
import type { MergeRequest } from '../bridge/forgeMessages'
import { discussionsKey, loadTaskDiscussions, placeOf, sendDiscussionToClaude, useDiscussionsStore } from '../task/taskDiscussions'

interface TaskDiscussionsProps {
  path: string
  mergeRequest: MergeRequest
  claudePane: string
}

const REFRESH_MS = 60_000
const SECTION = 'text-[11px] font-semibold text-tily-muted uppercase'
const SMALL = 'shrink-0 cursor-pointer rounded border border-tily-line px-[6px] py-[1px] text-[11px] text-tily-ink hover:bg-tily-green-hover'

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
          <li key={discussion.id} data-discussion={discussion.id} className="rounded border border-tily-line px-2 py-[6px]">
            <div className="flex items-center gap-2 text-[11px] text-tily-muted">
              <span className="min-w-0 flex-1 truncate" data-tip={placeOf(discussion)}>
                {discussion.notes[0]?.author || 'anonyme'} · {placeOf(discussion)}
                {discussion.notes.length > 1 ? ` · ${discussion.notes.length - 1} réponse${discussion.notes.length > 2 ? 's' : ''}` : ''}
              </span>
              <button type="button" className={SMALL} data-tip="La discussion et ses réponses, dans « Envoyer à Claude »" onClick={() => sendDiscussionToClaude(claudePane, mergeRequest, discussion)}>
                Envoyer à Claude
              </button>
            </div>
            <p className="mt-1 line-clamp-3 text-[12px] whitespace-pre-wrap text-tily-ink" data-tip={discussion.notes[0]?.body}>
              {discussion.notes[0]?.body}
            </p>
          </li>
        ))}
      </ul>
    </div>
  )
}
