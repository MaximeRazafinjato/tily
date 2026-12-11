import { useEffect, useRef, useState, type PointerEvent } from 'react'
import type { BrowserDownload } from '../bridge/browserMessages'
import { answerBrowserDownload } from '../browser/browserActions'
import { downloadConfirmationOpen, useBrowserStore } from '../store/browserStore'
import { keepTabInside } from './focusTrap'
import { GIT_PRIMARY, GIT_SECONDARY } from './rightPanelStyles'

const ARM_DELAY_MS = 600
const KIBIBYTE = 1024
const MEBIBYTE = KIBIBYTE * KIBIBYTE
const TITLE = 'Télécharger ce fichier ?'
const LABEL = 'text-[11px] text-tily-muted'
const VALUE = 'min-w-0 text-[12px] break-all text-tily-ink'

const sizeFormat = new Intl.NumberFormat('fr-FR', { maximumFractionDigits: 1 })

const formatSize = (bytes?: number): string => {
  if (bytes === undefined) {
    return 'inconnue'
  }
  return bytes < MEBIBYTE ? `${Math.max(1, Math.ceil(bytes / KIBIBYTE))} Ko` : `${sizeFormat.format(bytes / MEBIBYTE)} Mo`
}

const waitingLabel = (waiting: number): string => (waiting === 1 ? 'Un autre téléchargement attend après celui-ci.' : `${waiting} autres téléchargements attendent après celui-ci.`)

function DownloadConfirmContent({ download, waiting }: { download: BrowserDownload; waiting: number }) {
  const cancelRef = useRef<HTMLButtonElement>(null)
  const [armed, setArmed] = useState(false)

  useEffect(() => {
    const previous = document.activeElement instanceof HTMLElement ? document.activeElement : null
    cancelRef.current?.focus()
    const timer = setTimeout(() => setArmed(true), ARM_DELAY_MS)
    const handleDocumentKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault()
        event.stopPropagation()
        answerBrowserDownload(download, false)
      }
    }
    document.addEventListener('keydown', handleDocumentKeyDown, true)
    return () => {
      clearTimeout(timer)
      document.removeEventListener('keydown', handleDocumentKeyDown, true)
      if (previous?.isConnected && !downloadConfirmationOpen()) {
        previous.focus()
      }
    }
  }, [download])

  const handleCancel = () => answerBrowserDownload(download, false)
  const handleDownload = () => {
    if (armed) {
      answerBrowserDownload(download, true)
    }
  }
  const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget) {
      handleCancel()
    }
  }

  return (
    <div className="absolute inset-0 z-40 flex items-start justify-center bg-tily-paper/60 pt-[12vh]" onPointerDown={handleBackdropPointerDown}>
      <div role="alertdialog" aria-label={TITLE} className="flex w-[500px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={keepTabInside}>
        <div className="flex items-center justify-between gap-3 border-b border-tily-line px-4 py-3">
          <h2 className="text-[15px] font-semibold text-tily-ink">{TITLE}</h2>
        </div>
        <div className="flex flex-col gap-3 px-4 py-4">
          <dl className="grid grid-cols-[auto_1fr] items-baseline gap-x-3 gap-y-2">
            <dt className={LABEL}>Fichier</dt>
            <dd className={`${VALUE} font-semibold`}>{download.name}</dd>
            <dt className={LABEL}>Taille</dt>
            <dd className={VALUE}>{formatSize(download.size)}</dd>
            <dt className={LABEL}>Site</dt>
            <dd className={VALUE}>{download.host || 'inconnu'}</dd>
          </dl>
          <p className="text-[11px] text-tily-muted">Sans réponse dans les 2 minutes, le téléchargement est annulé.{waiting > 0 ? ` ${waitingLabel(waiting)}` : ''}</p>
        </div>
        <div className="flex items-center justify-end gap-2 border-t border-tily-line px-4 py-3">
          <button ref={cancelRef} type="button" className={`${GIT_SECONDARY} py-1.5`} data-tip="Entrée ou Échap" onClick={handleCancel}>
            Annuler
          </button>
          <button type="button" className={`${GIT_PRIMARY} py-1.5 aria-disabled:cursor-default aria-disabled:opacity-50`} aria-disabled={!armed} onClick={handleDownload}>
            Télécharger
          </button>
        </div>
      </div>
    </div>
  )
}

export function DownloadConfirmDialog() {
  const downloads = useBrowserStore((state) => state.downloads)
  const download = downloads[0]
  return download ? <DownloadConfirmContent key={download.id} download={download} waiting={downloads.length - 1} /> : null
}
