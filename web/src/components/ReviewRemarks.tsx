import { useEffect, useRef, type ChangeEvent, type KeyboardEvent } from 'react'
import type { ForgeDiscussion } from '../bridge/forgeMessages'
import { ReviewCommentStatus, type ReviewComment, type ReviewMergeRequest } from '../bridge/reviewMessages'
import { saveReviewComment, sendReviewRemarks, startReviewComment } from '../review/reviewCommentActions'
import { linesRange, useReviewStore, type ReviewComposer, type ReviewLines } from '../store/reviewStore'
import { openReviewPublish, usePublishStore } from '../review/reviewPublishActions'
import { showReviewThread } from '../review/reviewThreads'
import { DiscussionItem } from './DiscussionItem'
import { ReviewPublishPanel } from './ReviewPublishPanel'
import { ReviewRemarkCard } from './ReviewRemarkCard'

interface ReviewRemarksProps {
  forClaude: boolean
  root: string
  mergeRequest: ReviewMergeRequest | null
  threads: ForgeDiscussion[]
  comments: ReviewComment[]
  composer: ReviewComposer | null
  lines: ReviewLines | null
  selected: string | null
}

const BUTTON = 'cursor-pointer rounded border px-[8px] py-[3px] text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`

const rangeLabel = (line: number, endLine: number): string => (endLine > line ? `lignes ${line} à ${endLine}` : `ligne ${line}`)

const fileName = (path: string): string => path.slice(path.lastIndexOf('/') + 1)

const STATUS_ORDER: Record<ReviewCommentStatus, number> = { [ReviewCommentStatus.Suggested]: -1, [ReviewCommentStatus.Draft]: 0, [ReviewCommentStatus.Sent]: 1, [ReviewCommentStatus.Resolved]: 2 }

const ordered = (comments: ReviewComment[]): ReviewComment[] =>
  [...comments].sort((a, b) => STATUS_ORDER[a.status] - STATUS_ORDER[b.status] || a.path.localeCompare(b.path) || a.line - b.line)

function ComposerCard({ composer }: { composer: ReviewComposer }) {
  const textRef = useRef<HTMLTextAreaElement>(null)

  useEffect(() => {
    const text = textRef.current
    if (text) {
      text.focus()
      text.setSelectionRange(text.value.length, text.value.length)
    }
  }, [composer.id, composer.path, composer.line])

  const handleChange = (event: ChangeEvent<HTMLTextAreaElement>) => useReviewStore.getState().setComposerText(event.target.value)
  const handleCancel = () => {
    useReviewStore.getState().closeComposer()
    document.querySelector<HTMLElement>('[data-review]')?.focus()
  }
  const handleKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === 'Enter' && event.ctrlKey) {
      event.preventDefault()
      event.stopPropagation()
      saveReviewComment()
    } else if (event.key === 'Escape') {
      event.preventDefault()
      event.stopPropagation()
      handleCancel()
    }
  }

  return (
    <div className="m-[8px] flex flex-col gap-[6px] rounded-md border border-tily-green bg-tily-paper p-[8px]">
      <span className="text-[11px] text-tily-muted">
        {composer.id ? 'Modifier la remarque' : 'Nouvelle remarque'} · {fileName(composer.path)}, {rangeLabel(composer.line, composer.endLine)}
      </span>
      <textarea
        ref={textRef}
        rows={4}
        value={composer.text}
        aria-label="Texte de la remarque"
        className="w-full resize-y rounded border border-tily-line bg-tily-panel px-[8px] py-[6px] text-[12px] text-tily-ink outline-none focus:border-tily-green"
        onChange={handleChange}
        onKeyDown={handleKeyDown}
      />
      <div className="flex justify-end gap-[6px]">
        <button type="button" className={SECONDARY} data-tip="Échap" onClick={handleCancel}>
          Annuler
        </button>
        <button type="button" className={PRIMARY} data-tip="Ctrl+Entrée" onClick={saveReviewComment}>
          {composer.id ? 'Enregistrer' : 'Ajouter la remarque'}
        </button>
      </div>
    </div>
  )
}

export function ReviewRemarks({ forClaude, root, mergeRequest, threads, comments, composer, lines, selected }: ReviewRemarksProps) {
  const drafts = comments.filter((comment) => comment.status === ReviewCommentStatus.Draft).length
  const selection = lines ? linesRange(lines) : null
  const publishing = usePublishStore((state) => state.open)
  return (
    <aside aria-label="Remarques" className="flex w-[320px] shrink-0 flex-col border-l border-tily-line">
      <div className="flex h-[28px] shrink-0 items-center gap-[8px] border-b border-tily-line px-[10px] text-[11px] text-tily-muted">
        <span className="flex-1">Remarques {comments.length > 0 ? comments.length : ''}</span>
        {forClaude && (
          <button type="button" className={PRIMARY} disabled={drafts === 0} data-tip="Toutes les remarques en brouillon, en un seul message à Claude (Ctrl+Entrée)" onClick={sendReviewRemarks}>
            {drafts > 1 ? `Envoyer ${drafts} remarques` : 'Envoyer la remarque'}
          </button>
        )}
        {!forClaude && !publishing && (
          <button type="button" className={PRIMARY} data-tip="Commenter, demander des modifications ou approuver, avec vos remarques en brouillon" onClick={openReviewPublish}>
            Publier la revue{drafts > 0 ? ` (${drafts})` : ''}
          </button>
        )}
      </div>
      <div className="min-h-0 flex-1 overflow-y-auto pb-[8px]">
        {publishing && <ReviewPublishPanel drafts={drafts} />}
        {mergeRequest && threads.length > 0 && (
          <div data-review-threads="" className="mx-[8px] mb-[8px]">
            <div className="py-[4px] text-[11px] font-semibold text-tily-muted uppercase">Fils ouverts {threads.length}</div>
            <ul className="flex flex-col gap-[6px]">
              {threads.map((thread) => (
                <DiscussionItem key={thread.id} path={root} mergeRequest={mergeRequest} discussion={thread} onShow={showReviewThread} />
              ))}
            </ul>
          </div>
        )}
        {composer ? (
          <ComposerCard composer={composer} />
        ) : (
          selection &&
          selected && (
            <button type="button" className={`${SECONDARY} m-[8px]`} data-tip="C" onClick={startReviewComment}>
              Commenter {fileName(selected)}, {rangeLabel(selection.line, selection.endLine)}
            </button>
          )
        )}
        {comments.length === 0 && !composer && !selection && <p className="px-[10px] py-[8px] text-[12px] text-tily-muted">Cliquez une ligne du diff (Maj + clic pour une plage), puis C pour la commenter.</p>}
        {ordered(comments).map((comment) => (
          <ReviewRemarkCard key={comment.id} comment={comment} published={!forClaude} />
        ))}
      </div>
    </aside>
  )
}
