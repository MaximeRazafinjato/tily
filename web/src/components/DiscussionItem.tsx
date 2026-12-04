import { useState, type ChangeEvent, type KeyboardEvent } from 'react'
import type { ForgeDiscussion, MergeRequest } from '../bridge/forgeMessages'
import { placeOf, replyToDiscussion, resolveDiscussion, sendDiscussionToClaude } from '../task/taskDiscussions'

const SMALL = 'shrink-0 cursor-pointer rounded border border-tily-line px-[6px] py-[1px] text-[11px] text-tily-ink hover:bg-tily-green-hover disabled:cursor-default disabled:opacity-50'
const MAX_REPLY = 10_000

interface DiscussionItemProps {
  path: string
  mergeRequest: Pick<MergeRequest, 'number' | 'reference'>
  discussion: ForgeDiscussion
  claudePane?: string
  onShow?: (discussion: ForgeDiscussion) => void
}

export function DiscussionItem({ path, mergeRequest, discussion, claudePane, onShow }: DiscussionItemProps) {
  const [draft, setDraft] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const author = discussion.notes[0]?.author || 'anonyme'
  const replies = discussion.notes.length - 1

  const run = (action: () => Promise<void>, done: () => void) => {
    setBusy(true)
    setError(null)
    action().then(done, (failure: Error) => setError(failure.message)).finally(() => setBusy(false))
  }
  const handleSend = () => claudePane && sendDiscussionToClaude(claudePane, mergeRequest, discussion)
  const handleShow = () => onShow?.(discussion)
  const handleReply = () => setDraft('')
  const handleCancel = () => setDraft(null)
  const handleDraftChange = (event: ChangeEvent<HTMLTextAreaElement>) => setDraft(event.target.value)
  const handlePublish = () => {
    if (draft?.trim()) {
      run(() => replyToDiscussion(path, mergeRequest.number, discussion.id, draft), () => setDraft(null))
    }
  }
  const handleResolve = () => run(() => resolveDiscussion(path, mergeRequest.number, discussion.id), () => undefined)
  const handleDraftKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === 'Enter' && event.ctrlKey) {
      event.preventDefault()
      handlePublish()
    } else if (event.key === 'Escape') {
      event.preventDefault()
      event.stopPropagation()
      handleCancel()
    }
  }

  return (
    <li data-discussion={discussion.id} className="rounded border border-tily-line px-2 py-[6px]">
      <div className="flex items-center gap-2 text-[11px] text-tily-muted">
        {onShow ? (
          <button type="button" className="min-w-0 flex-1 cursor-pointer truncate text-left hover:text-tily-ink" data-tip={`Aller à ${placeOf(discussion)}`} onClick={handleShow}>
            {author} · {placeOf(discussion)}
            {replies > 0 ? ` · ${replies} réponse${replies > 1 ? 's' : ''}` : ''}
          </button>
        ) : (
          <span className="min-w-0 flex-1 truncate" data-tip={placeOf(discussion)}>
            {author} · {placeOf(discussion)}
            {replies > 0 ? ` · ${replies} réponse${replies > 1 ? 's' : ''}` : ''}
          </span>
        )}
        {claudePane && (
          <button type="button" className={SMALL} data-tip="La discussion et ses réponses, dans « Envoyer à Claude »" onClick={handleSend}>
            Envoyer à Claude
          </button>
        )}
        {draft === null && (
          <button type="button" className={SMALL} disabled={busy} data-tip={`Répondre sur ${mergeRequest.reference}, en votre nom`} onClick={handleReply}>
            Répondre
          </button>
        )}
        <button type="button" className={SMALL} disabled={busy} data-tip={`Marque la discussion résolue sur ${mergeRequest.reference}`} onClick={handleResolve}>
          Résoudre
        </button>
      </div>
      <p className="mt-1 line-clamp-3 text-[12px] whitespace-pre-wrap text-tily-ink" data-tip={discussion.notes[0]?.body}>
        {discussion.notes[0]?.body}
      </p>
      {replies > 0 && (
        <p className="mt-1 line-clamp-2 text-[11px] whitespace-pre-wrap text-tily-ink-soft" data-tip={discussion.notes.at(-1)?.body}>
          {discussion.notes.at(-1)?.author || 'anonyme'} : {discussion.notes.at(-1)?.body}
        </p>
      )}
      {draft !== null && (
        <div className="mt-1 flex flex-col gap-1">
          <textarea
            autoFocus
            rows={3}
            maxLength={MAX_REPLY}
            aria-label={`Réponse à ${author}`}
            className="w-full resize-y rounded border border-tily-line bg-tily-paper px-2 py-1 text-[12px] text-tily-ink outline-none focus:border-tily-green"
            value={draft}
            onChange={handleDraftChange}
            onKeyDown={handleDraftKeyDown}
          />
          <div className="flex justify-end gap-2">
            <button type="button" className={SMALL} data-tip="Échap" onClick={handleCancel}>
              Annuler
            </button>
            <button type="button" className={SMALL} disabled={busy || !draft.trim()} data-tip="Ctrl+Entrée" onClick={handlePublish}>
              Publier la réponse
            </button>
          </div>
        </div>
      )}
      {error && <p className="mt-1 text-[11px] text-tily-error">{error}</p>}
    </li>
  )
}
