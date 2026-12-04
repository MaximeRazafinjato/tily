import { useEffect, useMemo, useRef, type KeyboardEvent } from 'react'
import { useShallow } from 'zustand/react/shallow'
import { ReviewScope } from '../bridge/reviewMessages'
import { closeReview, moveReviewFile, toggleReviewSeen } from '../review/reviewActions'
import { sendReviewRemarks, startReviewComment } from '../review/reviewCommentActions'
import { useMergeRequestThreads } from '../review/reviewThreads'
import { useReviewStore } from '../store/reviewStore'
import { ReviewDiffView } from './ReviewDiffView'
import { ReviewFileList } from './ReviewFileList'
import { ReviewHeader } from './ReviewHeader'
import { ReviewRemarks } from './ReviewRemarks'

const EDITABLE = 'input, textarea, [contenteditable="true"]'

const handleKeyDown = (event: KeyboardEvent<HTMLElement>) => {
  if (event.defaultPrevented || event.altKey || event.metaKey || (event.target as HTMLElement).closest(EDITABLE)) {
    return
  }
  if (event.ctrlKey) {
    if (event.key !== 'Enter') {
      return
    }
    sendReviewRemarks()
    event.preventDefault()
    event.stopPropagation()
    return
  }
  switch (event.key) {
    case 'Escape':
      closeReview()
      break
    case 'c':
    case 'C':
      startReviewComment()
      break
    case 'j':
    case 'J':
      moveReviewFile(1)
      break
    case 'k':
    case 'K':
      moveReviewFile(-1)
      break
    case 'v':
    case 'V':
      toggleReviewSeen()
      break
    default:
      return
  }
  event.preventDefault()
  event.stopPropagation()
}

const handleToggleSeen = () => toggleReviewSeen()

export function ReviewView() {
  const { open, summary, scope, loading, error, selected, diff, diffError, lines, composer } = useReviewStore(
    useShallow((store) => ({
      open: store.open,
      summary: store.summary,
      scope: store.scope,
      loading: store.loading,
      error: store.error,
      selected: store.selected,
      diff: store.diff,
      diffError: store.diffError,
      lines: store.lines,
      composer: store.composer,
    })),
  )
  const rootRef = useRef<HTMLElement>(null)
  const fileComments = useMemo(() => summary?.comments.filter((comment) => comment.path === selected) ?? [], [summary, selected])
  const mergeRequest = useReviewStore((state) => state.mergeRequest)
  const threads = useMergeRequestThreads(summary?.scope === ReviewScope.MergeRequest ? summary.root : undefined, mergeRequest)
  const openThreads = useMemo(() => threads.filter((thread) => !thread.resolved), [threads])
  const fileThreads = useMemo(() => openThreads.filter((thread) => thread.path === selected), [openThreads, selected])

  useEffect(() => {
    if (open) {
      rootRef.current?.focus()
    }
  }, [open])

  if (!open) {
    return null
  }
  const file = summary?.files.find((candidate) => candidate.path === selected)

  return (
    <section ref={rootRef} tabIndex={-1} aria-label="Revue de branche" data-review="" className="absolute inset-0 z-30 flex flex-col bg-tily-panel outline-none" onKeyDown={handleKeyDown}>
      <ReviewHeader summary={summary} scope={scope} loading={loading} />
      {error && <p className="border-b border-tily-line px-[12px] py-[8px] text-[12px] text-tily-error">{error}</p>}
      <div className="flex min-h-0 flex-1">
        <div className="flex w-[300px] shrink-0 flex-col border-r border-tily-line">
          <div className="flex h-[28px] shrink-0 items-center px-[10px] text-[11px] text-tily-muted">Fichiers {summary ? summary.files.length : ''}</div>
          {summary && <ReviewFileList files={summary.files} selected={selected} />}
        </div>
        <div className="flex min-w-0 flex-1 flex-col">
          {file ? (
            <>
              <div className="flex h-[28px] shrink-0 items-center gap-[8px] border-b border-tily-line px-[12px] text-[12px]">
                <span className="min-w-0 flex-1 truncate text-tily-ink" data-tip={file.oldPath ? `${file.oldPath} → ${file.path}` : file.path}>
                  {file.path}
                </span>
                <label className="flex shrink-0 cursor-pointer items-center gap-[6px] text-tily-ink-soft" data-tip="Marquer comme vu (V)">
                  <input type="checkbox" checked={file.seen} className="accent-[var(--color-tily-green)]" onChange={handleToggleSeen} />
                  Vu
                </label>
              </div>
              <ReviewDiffView key={`${summary?.from}\n${summary?.to}\n${file.path}`} diff={diff} error={diffError} comments={fileComments} threads={fileThreads} lines={lines} />
            </>
          ) : (
            <p className="p-[16px] text-[12px] text-tily-muted">{loading ? 'Lecture de la branche…' : summary?.files.length === 0 ? 'Aucune modification dans cette portée.' : ''}</p>
          )}
        </div>
        {summary && <ReviewRemarks forClaude={summary.scope !== ReviewScope.MergeRequest} root={summary.root} mergeRequest={mergeRequest} threads={openThreads} comments={summary.comments} composer={composer} lines={lines} selected={selected} />}
      </div>
    </section>
  )
}
