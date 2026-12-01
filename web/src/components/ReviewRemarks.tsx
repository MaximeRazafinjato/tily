import { useEffect, useRef, type ChangeEvent, type KeyboardEvent } from 'react'
import { ReviewCommentStatus, type ReviewComment } from '../bridge/reviewMessages'
import { deleteReviewComment, editReviewComment, saveReviewComment, sendReviewRemarks, showReviewComment, startReviewComment } from '../review/reviewCommentActions'
import { linesRange, useReviewStore, type ReviewComposer, type ReviewLines } from '../store/reviewStore'
import { Icon } from './Icon'
import { IconName } from './iconName'

interface ReviewRemarksProps {
  comments: ReviewComment[]
  composer: ReviewComposer | null
  lines: ReviewLines | null
  selected: string | null
}

const BUTTON = 'cursor-pointer rounded border px-[8px] py-[3px] text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const ICON_BUTTON = 'cursor-pointer rounded p-[2px] text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink'

const STATUS_LABELS: Record<ReviewCommentStatus, string> = {
  [ReviewCommentStatus.Draft]: 'Brouillon',
  [ReviewCommentStatus.Sent]: 'Envoyée',
  [ReviewCommentStatus.Resolved]: 'Résolue',
}

const rangeLabel = (line: number, endLine: number): string => (endLine > line ? `lignes ${line} à ${endLine}` : `ligne ${line}`)

const fileName = (path: string): string => path.slice(path.lastIndexOf('/') + 1)

const STATUS_ORDER: Record<ReviewCommentStatus, number> = { [ReviewCommentStatus.Draft]: 0, [ReviewCommentStatus.Sent]: 1, [ReviewCommentStatus.Resolved]: 2 }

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

function RemarkCard({ comment }: { comment: ReviewComment }) {
  const handleShow = () => showReviewComment(comment.id)
  const handleEdit = () => editReviewComment(comment.id)
  const handleDelete = () => deleteReviewComment(comment.id)
  const draft = comment.status === ReviewCommentStatus.Draft
  return (
    <div className={`mx-[8px] mb-[6px] rounded-md border border-tily-line px-[8px] py-[6px] ${comment.status === ReviewCommentStatus.Resolved ? 'opacity-60' : ''}`} data-review-comment={comment.id}>
      <div className="flex items-center gap-[6px] text-[11px] text-tily-muted">
        <button type="button" className="min-w-0 flex-1 cursor-pointer truncate text-left hover:text-tily-ink" data-tip={comment.path} onClick={handleShow}>
          {fileName(comment.path)}:{comment.endLine > comment.line ? `${comment.line}-${comment.endLine}` : comment.line}
        </button>
        <span className={draft ? 'text-tily-status-waiting' : ''}>{STATUS_LABELS[comment.status]}</span>
        {draft && (
          <>
            <button type="button" className={ICON_BUTTON} aria-label="Modifier la remarque" data-tip="Modifier" onClick={handleEdit}>
              <Icon name={IconName.Pencil} />
            </button>
            <button type="button" className={ICON_BUTTON} aria-label="Supprimer la remarque" data-tip="Supprimer" onClick={handleDelete}>
              <Icon name={IconName.Close} />
            </button>
          </>
        )}
      </div>
      <p className="mt-[4px] text-[12px] whitespace-pre-wrap text-tily-ink">{comment.text}</p>
    </div>
  )
}

export function ReviewRemarks({ comments, composer, lines, selected }: ReviewRemarksProps) {
  const drafts = comments.filter((comment) => comment.status === ReviewCommentStatus.Draft).length
  const selection = lines ? linesRange(lines) : null
  return (
    <aside aria-label="Remarques" className="flex w-[320px] shrink-0 flex-col border-l border-tily-line">
      <div className="flex h-[28px] shrink-0 items-center gap-[8px] border-b border-tily-line px-[10px] text-[11px] text-tily-muted">
        <span className="flex-1">Remarques {comments.length > 0 ? comments.length : ''}</span>
        <button type="button" className={PRIMARY} disabled={drafts === 0} data-tip="Toutes les remarques en brouillon, en un seul message à Claude (Ctrl+Entrée)" onClick={sendReviewRemarks}>
          {drafts > 1 ? `Envoyer ${drafts} remarques` : 'Envoyer la remarque'}
        </button>
      </div>
      <div className="min-h-0 flex-1 overflow-y-auto pb-[8px]">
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
          <RemarkCard key={comment.id} comment={comment} />
        ))}
      </div>
    </aside>
  )
}
