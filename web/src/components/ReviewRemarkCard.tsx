import { ReviewCommentFate, ReviewCommentStatus, type ReviewComment } from '../bridge/reviewMessages'
import { deleteReviewComment, editReviewComment, resendReviewComment, resolveReviewComment, showReviewComment } from '../review/reviewCommentActions'
import { Icon } from './Icon'
import { IconName } from './iconName'

const ICON_BUTTON = 'cursor-pointer rounded p-[2px] text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink'
const ACTION = 'cursor-pointer rounded border border-tily-line px-[6px] py-[1px] text-[11px] text-tily-ink-soft hover:bg-tily-green-hover hover:text-tily-ink'

const FATE_LABELS: Record<ReviewCommentFate, string> = {
  [ReviewCommentFate.None]: 'Envoyée',
  [ReviewCommentFate.Answered]: 'Traitée par Claude',
  [ReviewCommentFate.Untouched]: 'Intacte',
  [ReviewCommentFate.Changed]: 'Ligne modifiée, sans réponse',
}

const FATE_TIPS: Record<ReviewCommentFate, string> = {
  [ReviewCommentFate.None]: 'Envoyée à Claude',
  [ReviewCommentFate.Answered]: 'Claude a dit ce qu’il a fait : vérifiez, puis résolvez ou renvoyez',
  [ReviewCommentFate.Untouched]: 'Les lignes visées n’ont pas changé depuis l’envoi : renvoyez-la si Claude l’a oubliée',
  [ReviewCommentFate.Changed]: 'Les lignes visées ont changé, sans réponse de Claude : à vérifier',
}

const FATE_CLASSES: Record<ReviewCommentFate, string> = {
  [ReviewCommentFate.None]: '',
  [ReviewCommentFate.Answered]: 'text-tily-green-deep',
  [ReviewCommentFate.Untouched]: '',
  [ReviewCommentFate.Changed]: 'text-tily-warning',
}

const fileName = (path: string): string => path.slice(path.lastIndexOf('/') + 1)

const statusOf = (comment: ReviewComment, published: boolean): { label: string; tip: string; classes: string } => {
  if (comment.status === ReviewCommentStatus.Suggested) {
    return { label: 'Suggestion', tip: 'Proposée par le relecteur Claude : gardez-la, elle devient votre remarque, ou écartez-la', classes: 'text-tily-green-deep' }
  }
  if (comment.status === ReviewCommentStatus.Draft) {
    return { label: 'Brouillon', tip: published ? 'Part avec la prochaine publication' : 'Part avec le prochain envoi', classes: 'text-tily-status-waiting' }
  }
  if (published && comment.status === ReviewCommentStatus.Sent) {
    return { label: 'Publiée', tip: 'Publiée sur la MR/PR', classes: 'text-tily-green-deep' }
  }
  if (comment.status === ReviewCommentStatus.Resolved) {
    return { label: 'Résolue', tip: 'Résolue par vous', classes: '' }
  }
  return { label: FATE_LABELS[comment.fate], tip: FATE_TIPS[comment.fate], classes: FATE_CLASSES[comment.fate] }
}

export function ReviewRemarkCard({ comment, published = false }: { comment: ReviewComment; published?: boolean }) {
  const handleShow = () => showReviewComment(comment.id)
  const handleEdit = () => editReviewComment(comment.id)
  const handleDelete = () => deleteReviewComment(comment.id)
  const handleResolve = () => resolveReviewComment(comment.id, true)
  const handleReopen = () => resolveReviewComment(comment.id, false)
  const handleResend = () => resendReviewComment(comment.id)
  const status = statusOf(comment, published)
  const draft = comment.status === ReviewCommentStatus.Draft
  const suggested = comment.status === ReviewCommentStatus.Suggested
  const resolved = comment.status === ReviewCommentStatus.Resolved
  return (
    <div className={`mx-[8px] mb-[6px] rounded-md border border-tily-line px-[8px] py-[6px] ${resolved ? 'opacity-60' : ''}`} data-review-comment={comment.id}>
      <div className="flex items-center gap-[6px] text-[11px] text-tily-muted">
        <button type="button" className="min-w-0 flex-1 cursor-pointer truncate text-left hover:text-tily-ink" data-tip={comment.path} onClick={handleShow}>
          {fileName(comment.path)}:{comment.endLine > comment.line ? `${comment.line}-${comment.endLine}` : comment.line}
        </button>
        <span className={status.classes} data-tip={status.tip}>
          {status.label}
        </span>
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
      {suggested && <p className="mt-[4px] text-[11px] font-semibold text-tily-green-deep">Claude relecteur</p>}
      <p className="mt-[4px] text-[12px] whitespace-pre-wrap text-tily-ink">{comment.text}</p>
      {comment.reply && (
        <p className="mt-[6px] rounded bg-tily-green-soft px-[6px] py-[4px] text-[12px] whitespace-pre-wrap text-tily-ink">
          <span className="font-semibold">Claude : </span>
          {comment.reply}
        </p>
      )}
      {suggested && (
        <div className="mt-[6px] flex justify-end gap-[6px]">
          <button type="button" className={ACTION} onClick={handleDelete}>
            Écarter
          </button>
          <button type="button" className={ACTION} data-tip="Devient votre remarque, en brouillon : elle part avec le prochain envoi" onClick={handleResend}>
            Garder
          </button>
        </div>
      )}
      {!draft && !suggested && !published && (
        <div className="mt-[6px] flex justify-end gap-[6px]">
          {resolved ? (
            <button type="button" className={ACTION} onClick={handleReopen}>
              Rouvrir
            </button>
          ) : (
            <>
              <button type="button" className={ACTION} data-tip="Repasse en brouillon pour partir avec le prochain envoi" onClick={handleResend}>
                Renvoyer
              </button>
              <button type="button" className={ACTION} onClick={handleResolve}>
                Résoudre
              </button>
            </>
          )}
        </div>
      )}
    </div>
  )
}
