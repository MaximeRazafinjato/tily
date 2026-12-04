import type { ChangeEvent, KeyboardEvent } from 'react'
import { ReviewVerdict } from '../bridge/reviewMessages'
import { changeReviewPublish, closeReviewPublish, publishReview, usePublishStore } from '../review/reviewPublishActions'

interface ReviewPublishPanelProps {
  drafts: number
}

const VERDICTS: { verdict: ReviewVerdict; label: string; tip: string }[] = [
  { verdict: ReviewVerdict.Comment, label: 'Commenter', tip: 'Publie le message et les remarques, sans avis' },
  { verdict: ReviewVerdict.RequestChanges, label: 'Demander des modifications', tip: 'Le message est obligatoire. Sur GitLab, votre approbation éventuelle est retirée' },
  { verdict: ReviewVerdict.Approve, label: 'Approuver', tip: 'Publie et approuve la MR/PR' },
]

const BUTTON = 'cursor-pointer rounded border px-[8px] py-[3px] text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`

const handleBodyChange = (event: ChangeEvent<HTMLTextAreaElement>) => changeReviewPublish({ body: event.target.value })

const handlePublish = () => void publishReview()

const handleKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
  if (event.key === 'Enter' && event.ctrlKey) {
    event.preventDefault()
    event.stopPropagation()
    handlePublish()
  } else if (event.key === 'Escape') {
    event.preventDefault()
    event.stopPropagation()
    closeReviewPublish()
  }
}

export function ReviewPublishPanel({ drafts }: ReviewPublishPanelProps) {
  const { verdict, body, busy, error } = usePublishStore()
  const label = drafts > 0 ? `Publier ${drafts > 1 ? `${drafts} remarques` : 'la remarque'}` : 'Publier'
  return (
    <div data-review-publish="" className="m-[8px] flex flex-col gap-[6px] rounded-md border border-tily-green px-[8px] py-[8px]">
      <div role="radiogroup" aria-label="Avis" className="flex flex-col gap-[4px]">
        {VERDICTS.map((entry) => (
          <label key={entry.verdict} className="flex items-center gap-2 text-[12px] text-tily-ink" data-tip={entry.tip}>
            <input type="radio" name="review-verdict" checked={verdict === entry.verdict} onChange={() => changeReviewPublish({ verdict: entry.verdict })} />
            {entry.label}
          </label>
        ))}
      </div>
      <textarea
        rows={3}
        value={body}
        aria-label="Message de la revue"
        placeholder="Message de la revue (facultatif pour commenter ou approuver)"
        className="w-full resize-y rounded border border-tily-line bg-tily-panel px-[8px] py-[6px] text-[12px] text-tily-ink outline-none focus:border-tily-green"
        autoFocus
        onChange={handleBodyChange}
        onKeyDown={handleKeyDown}
      />
      {error && <p className="text-[12px] text-tily-error">{error}</p>}
      <div className="flex justify-end gap-[6px]">
        <button type="button" className={SECONDARY} data-tip="Échap" onClick={closeReviewPublish}>
          Annuler
        </button>
        <button type="button" className={PRIMARY} disabled={busy} data-tip="Ctrl+Entrée" onClick={handlePublish}>
          {busy ? 'Publication…' : label}
        </button>
      </div>
    </div>
  )
}
