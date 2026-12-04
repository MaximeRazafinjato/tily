import { useMemo, useRef, type MouseEvent } from 'react'
import type { ForgeDiscussion } from '../bridge/forgeMessages'
import { GitDiffLineKind, type GitDiff } from '../bridge/gitMessages'
import { ReviewCommentStatus, type ReviewComment } from '../bridge/reviewMessages'
import { diffRowsOf, DiffRowKind, type DiffRow } from '../git/gitDiffRows'
import { pickReviewLine } from '../review/reviewCommentActions'
import { linesRange, type ReviewLines } from '../store/reviewStore'
import { GitDiffCode } from './GitDiffCode'
import { useDiffHighlight } from './useDiffHighlight'
import { useVirtualRows } from './useVirtualRows'

interface ReviewDiffViewProps {
  diff: GitDiff | null
  error: string | null
  comments: ReviewComment[]
  threads: ForgeDiscussion[]
  lines: ReviewLines | null
}

const LINE_HEIGHT = 18
const LINE_SELECTOR = '[data-review-line]'

const LINE_CLASSES: Record<GitDiffLineKind, string> = {
  [GitDiffLineKind.Context]: 'text-tily-terminal-ink',
  [GitDiffLineKind.Added]: 'bg-tily-diff-added text-tily-diff-added-ink',
  [GitDiffLineKind.Removed]: 'bg-tily-diff-removed text-tily-diff-removed-ink',
  [GitDiffLineKind.Note]: 'text-tily-muted italic',
}

const LINE_SIGNS: Record<GitDiffLineKind, string> = {
  [GitDiffLineKind.Context]: ' ',
  [GitDiffLineKind.Added]: '+',
  [GitDiffLineKind.Removed]: '−',
  [GitDiffLineKind.Note]: ' ',
}

const SELECTED = 'shadow-[inset_3px_0_0_var(--color-tily-focus)] brightness-125'

const commentsByLine = (comments: ReviewComment[]): Map<number, ReviewComment[]> => {
  const result = new Map<number, ReviewComment[]>()
  for (const comment of comments.filter((candidate) => candidate.status !== ReviewCommentStatus.Resolved)) {
    for (let line = comment.line; line <= comment.endLine; line++) {
      result.set(line, [...(result.get(line) ?? []), comment])
    }
  }
  return result
}

const threadsByLine = (threads: ForgeDiscussion[]): Map<number, ForgeDiscussion[]> => {
  const result = new Map<number, ForgeDiscussion[]>()
  for (const thread of threads) {
    if (thread.line) {
      result.set(thread.line, [...(result.get(thread.line) ?? []), thread])
    }
  }
  return result
}

const threadTip = (threads: ForgeDiscussion[]): string => threads.map((thread) => `${thread.notes[0]?.author || 'anonyme'} : ${thread.notes[0]?.body ?? ''}`).join('\n— ')

const renderRow = (row: DiffRow, index: number, marks: Map<number, ReviewComment[]>, threadMarks: Map<number, ForgeDiscussion[]>, range: { line: number; endLine: number } | null, highlighted: string | undefined) => {
  const style = { top: index * LINE_HEIGHT, height: LINE_HEIGHT }
  if (row.kind === DiffRowKind.Hunk || !row.line) {
    return (
      <div key={index} className={`absolute left-0 w-max min-w-full px-[10px] ${row.kind === DiffRowKind.Hunk ? 'bg-tily-panel text-tily-lane-1' : 'font-sans text-tily-muted italic'}`} style={style}>
        {row.text}
      </div>
    )
  }
  const { kind, old, new: next } = row.line
  const commentable = next !== undefined
  const selected = commentable && range !== null && next >= range.line && next <= range.endLine
  const remarks = commentable ? marks.get(next) : undefined
  const threads = commentable ? threadMarks.get(next) : undefined
  return (
    <div
      key={index}
      className={`absolute left-0 flex w-max min-w-full ${LINE_CLASSES[kind]} ${selected ? SELECTED : ''} ${commentable ? 'cursor-pointer' : ''}`}
      style={style}
      data-review-line={commentable ? next : undefined}
    >
      {threads && !remarks ? (
        <span className="flex w-[18px] shrink-0 items-center justify-center text-tily-lane-1" data-thread-line={next} data-tip={threadTip(threads)}>
          ◆
        </span>
      ) : (
        <span className="flex w-[18px] shrink-0 items-center justify-center text-tily-status-waiting" data-tip={remarks?.map((remark) => remark.text).join('\n— ')}>
          {remarks ? '●' : ''}
        </span>
      )}
      <span className="w-[46px] shrink-0 pr-[8px] text-right text-tily-muted select-none">{old ?? ''}</span>
      <span className="w-[46px] shrink-0 pr-[8px] text-right text-tily-muted select-none">{next ?? ''}</span>
      <span className="w-[16px] shrink-0 select-none">{LINE_SIGNS[kind]}</span>
      <GitDiffCode text={row.text} html={highlighted} />
    </div>
  )
}

export function ReviewDiffView({ diff, error, comments, threads, lines }: ReviewDiffViewProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const rows = useMemo(() => (diff ? diffRowsOf(diff) : []), [diff])
  const marks = useMemo(() => commentsByLine(comments), [comments])
  const threadMarks = useMemo(() => threadsByLine(threads), [threads])
  const highlighted = useDiffHighlight(diff, rows)
  const { range, handleScroll } = useVirtualRows(containerRef, rows.length, LINE_HEIGHT)

  if (error || !diff) {
    return <p className={`px-[12px] py-[10px] text-[12px] ${error ? 'text-tily-error' : 'text-tily-muted italic'}`}>{error ?? 'Chargement du diff…'}</p>
  }

  const handleClick = (event: MouseEvent<HTMLDivElement>) => {
    const line = (event.target as HTMLElement).closest<HTMLElement>(LINE_SELECTOR)?.dataset.reviewLine
    if (line) {
      pickReviewLine(Number(line), event.shiftKey)
    }
  }

  const selection = lines ? linesRange(lines) : null

  return (
    <div
      ref={containerRef}
      tabIndex={0}
      aria-label={`Diff de ${diff.path}`}
      data-review-diff=""
      className="relative min-h-0 flex-1 overflow-auto bg-tily-terminal font-mono text-[12px] leading-[18px] outline-none [tab-size:4]"
      onScroll={handleScroll}
      onClick={handleClick}
    >
      <div className="relative" style={{ height: rows.length * LINE_HEIGHT }}>
        {rows.slice(range.start, range.end).map((row, offset) => renderRow(row, range.start + offset, marks, threadMarks, selection, highlighted?.[range.start + offset]))}
      </div>
    </div>
  )
}
