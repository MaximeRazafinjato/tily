import { useEffect, useRef, type ChangeEvent, type KeyboardEvent, type PointerEvent } from 'react'
import { changeSplitNeed, closeSplitNeed, startSplit, useBatchStore } from '../batch/batchActions'
import { keepTabInside } from './focusTrap'

const TITLE = 'Découper un besoin'
const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px] disabled:cursor-default disabled:opacity-50'

const handleNeed = (event: ChangeEvent<HTMLTextAreaElement>) => changeSplitNeed(event.target.value)

const handleBackdrop = (event: PointerEvent<HTMLDivElement>) => {
  if (event.target === event.currentTarget) {
    closeSplitNeed()
  }
}

const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
  if (event.key === 'Escape') {
    event.preventDefault()
    closeSplitNeed()
  } else if (event.key === 'Enter' && event.ctrlKey) {
    event.preventDefault()
    startSplit()
  } else {
    keepTabInside(event)
  }
}

export function SplitNeedDialog() {
  const draft = useBatchStore((state) => state.draft)
  const needRef = useRef<HTMLTextAreaElement>(null)
  const open = draft !== null

  useEffect(() => {
    needRef.current?.focus()
  }, [open])

  if (!draft) {
    return null
  }
  return (
    <div className="absolute inset-0 z-40 flex items-start justify-center bg-tily-paper/60 pt-[10vh]" onPointerDown={handleBackdrop}>
      <div role="dialog" aria-label={TITLE} className="flex w-[620px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={handleKeyDown}>
        <div className="border-b border-tily-line px-4 py-3">
          <h2 className="text-[15px] font-semibold text-tily-ink">{TITLE}</h2>
          <p className="mt-1 text-[12px] text-tily-muted">Un Claude planificateur lit le code, sans le modifier, et propose des tâches avec leurs dépendances. Vous relisez le lot avant tout démarrage.</p>
        </div>
        <div className="flex flex-col gap-3 px-4 py-4">
          <textarea
            id="split-need"
            ref={needRef}
            rows={7}
            value={draft.need}
            aria-label="Besoin"
            placeholder="Les superviseurs voient et filtrent les dossiers de leur équipe, avec une page profil."
            className="w-full resize-y rounded border border-tily-line bg-tily-paper px-2.5 py-1.5 text-[13px] text-tily-ink outline-none focus:border-tily-green"
            onChange={handleNeed}
          />
          <span className="truncate text-[12px] text-tily-ink-soft" data-tip={draft.repository || undefined}>
            Dépôt : {draft.repository || 'lecture du dépôt du pane actif…'}
          </span>
          {draft.error && <p className="text-[12px] text-tily-error">{draft.error}</p>}
        </div>
        <div className="flex justify-end gap-2 border-t border-tily-line px-4 py-3">
          <button type="button" className={`${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`} data-tip="Échap" onClick={closeSplitNeed}>
            Annuler
          </button>
          <button type="button" className={`${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`} data-tip="Ctrl+Entrée" disabled={!draft.repository} onClick={startSplit}>
            Découper
          </button>
        </div>
      </div>
    </div>
  )
}
