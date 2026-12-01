import { useEffect, useRef, useState } from 'react'
import { consoleLine, errorCount, loadBrowserErrors, networkLine, sendBrowserErrorsToClaude, type BrowserErrorReport } from '../browser/browserErrors'
import { openDevTools } from '../browser/browserActions'

interface BrowserErrorsPanelProps {
  paneId: string
  url: string
  onClose: () => void
}

const BUTTON = 'cursor-pointer rounded border px-[8px] py-[2px] text-[12px]'
const ESCAPE = 'Escape'

export function BrowserErrorsPanel({ paneId, url, onClose }: BrowserErrorsPanelProps) {
  const [report, setReport] = useState<BrowserErrorReport | null>(null)
  const [failure, setFailure] = useState<string | null>(null)
  const panelRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    let alive = true
    loadBrowserErrors(paneId)
      .then((loaded) => alive && setReport(loaded))
      .catch((error: Error) => alive && setFailure(error.message))
    return () => {
      alive = false
    }
  }, [paneId])

  useEffect(() => {
    const handlePointerDown = (event: PointerEvent) => {
      if (!panelRef.current?.contains(event.target as Node) && !(event.target as Element).closest?.('[data-browser-errors-toggle]')) {
        onClose()
      }
    }
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === ESCAPE) {
        onClose()
      }
    }
    document.addEventListener('pointerdown', handlePointerDown)
    document.addEventListener('keydown', handleKeyDown)
    return () => {
      document.removeEventListener('pointerdown', handlePointerDown)
      document.removeEventListener('keydown', handleKeyDown)
    }
  }, [onClose])

  const handleSend = () => {
    if (report) {
      sendBrowserErrorsToClaude(url, report)
      onClose()
    }
  }
  const handleDevTools = () => {
    openDevTools(paneId)
    onClose()
  }

  return (
    <div ref={panelRef} role="dialog" aria-label="Erreurs de la page" data-browser-errors="" className="absolute top-[26px] right-2 z-30 flex max-h-[60%] w-[560px] max-w-[calc(100%-16px)] flex-col rounded-md border border-tily-line bg-tily-panel shadow-xl">
      <div className="flex shrink-0 items-center gap-2 border-b border-tily-line px-3 py-2">
        <span className="min-w-0 flex-1 truncate text-[12px] font-semibold text-tily-ink" data-tip={url}>
          Erreurs depuis le dernier chargement
        </span>
        <button type="button" className={`${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`} onClick={handleDevTools}>
          Outils de développement
        </button>
        <button type="button" className={`${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`} disabled={!report || errorCount(report) === 0} onClick={handleSend}>
          Envoyer à Claude…
        </button>
      </div>
      <ul className="min-h-0 flex-1 overflow-y-auto px-3 py-2 font-mono text-[11px] text-tily-ink-soft">
        {failure && <li className="text-tily-error">{failure}</li>}
        {!failure && !report && <li className="text-tily-muted">Lecture des erreurs…</li>}
        {report && errorCount(report) === 0 && <li className="text-tily-muted">Plus aucune erreur retenue pour ce chargement.</li>}
        {report?.console.map((entry) => (
          <li key={`c${entry.sequence}`} className="border-b border-tily-line/50 py-1 break-words">
            <span className="mr-2 text-tily-error">console</span>
            {consoleLine(entry)}
          </li>
        ))}
        {report?.network.map((entry) => (
          <li key={`n${entry.sequence}`} className="border-b border-tily-line/50 py-1 break-words">
            <span className="mr-2 text-tily-warning">réseau</span>
            {networkLine(entry)}
          </li>
        ))}
      </ul>
    </div>
  )
}
