import { useEffect, useRef, useState, type PointerEvent } from 'react'
import { usePasteStore, type PasteRequest } from '../store/pasteStore'
import { syncVisibleLines } from '../sync/syncVisibleText'
import { cancelPaste, confirmPaste } from '../terminal/terminalActions'
import { keepTabInside } from './focusTrap'

const PREVIEW_LINES = 8
const ARM_DELAY_MS = 600
const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px]'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft aria-disabled:cursor-default aria-disabled:opacity-50 aria-disabled:hover:bg-transparent`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const RUNS_EACH_LINE = 'Ce shell n’attend pas Entrée : chaque ligne collée s’exécute dès qu’elle arrive.'
const RECEIVED_NOTE = 'Cette note vient d’un autre PC et n’a pas été modifiée sur ce PC. Vérifiez son texte avant de l’envoyer au terminal : les caractères invisibles sont affichés en clair.'
const LINE_BREAK = '\n'
const RECEIVED_KEY = 'received'
const PASTE_KEY = 'paste'

const hiddenLinesLabel = (hidden: number): string => (hidden === 1 ? '… et 1 autre ligne' : `… et ${hidden} autres lignes`)

const titleOf = ({ visible, execute, lines }: PasteRequest): string => {
  if (!visible) {
    return `Coller ${lines.length} lignes ?`
  }
  return execute ? 'Exécuter la note reçue ?' : 'Envoyer la note reçue ?'
}

const confirmLabelOf = ({ visible, execute }: PasteRequest): string => {
  if (!visible) {
    return 'Coller et exécuter'
  }
  return execute ? 'Exécuter' : 'Envoyer'
}

function PasteConfirmContent({ request }: { request: PasteRequest }) {
  const { visible = false, runsEachLine = false, lines } = request
  const confirmRef = useRef<HTMLButtonElement>(null)
  const cancelRef = useRef<HTMLButtonElement>(null)
  const [armed, setArmed] = useState(!visible)
  const title = titleOf(request)
  const shownLines = visible ? lines : lines.slice(0, PREVIEW_LINES)
  const hidden = lines.length - shownLines.length

  useEffect(() => {
    const focusedButton = visible ? cancelRef : confirmRef
    const timer = visible ? setTimeout(() => setArmed(true), ARM_DELAY_MS) : undefined
    focusedButton.current?.focus()
    const handleDocumentKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault()
        cancelPaste()
      }
    }
    document.addEventListener('keydown', handleDocumentKeyDown)
    return () => {
      clearTimeout(timer)
      document.removeEventListener('keydown', handleDocumentKeyDown)
    }
  }, [visible])

  const handleConfirm = () => {
    if (armed) {
      confirmPaste()
    }
  }
  const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget) {
      cancelPaste()
    }
  }

  return (
    <div className="absolute inset-0 z-40 flex items-start justify-center bg-tily-paper/60 pt-[12vh]" onPointerDown={handleBackdropPointerDown}>
      <div role="alertdialog" aria-label={title} className="flex max-h-[76vh] w-[560px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={keepTabInside}>
        <div className="flex items-baseline justify-between border-b border-tily-line px-4 py-3">
          <h2 className="text-[15px] font-semibold text-tily-ink">{title}</h2>
        </div>
        <div className="flex min-h-0 flex-1 flex-col gap-3 overflow-y-auto px-4 py-4">
          {visible && <p className="text-[12px] text-tily-ink">{RECEIVED_NOTE}</p>}
          {(!visible || runsEachLine) && <p className="text-[12px] text-tily-warning">{RUNS_EACH_LINE}</p>}
          <pre className="overflow-x-auto rounded border border-tily-line bg-tily-terminal px-3 py-2 font-mono text-[12px] text-tily-terminal-ink">
            {visible ? syncVisibleLines(shownLines.join(LINE_BREAK)) : shownLines.join(LINE_BREAK)}
          </pre>
          {hidden > 0 && <p className="text-[11px] text-tily-muted">{hiddenLinesLabel(hidden)}</p>}
        </div>
        <div className="flex items-center justify-end gap-2 border-t border-tily-line px-4 py-3">
          <button ref={cancelRef} type="button" className={SECONDARY} data-tip={visible ? 'Entrée ou Échap' : 'Échap'} onClick={cancelPaste}>
            Annuler
          </button>
          <button ref={confirmRef} type="button" className={PRIMARY} data-tip={visible ? undefined : 'Entrée'} aria-disabled={!armed} onClick={handleConfirm}>
            {confirmLabelOf(request)}
          </button>
        </div>
      </div>
    </div>
  )
}

export function PasteConfirmDialog() {
  const request = usePasteStore((state) => state.request)
  return request ? <PasteConfirmContent key={request.visible ? RECEIVED_KEY : PASTE_KEY} request={request} /> : null
}
