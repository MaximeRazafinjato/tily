import { useRef } from 'react'
import type { SyncRescue } from '../bridge/syncMessages'
import { answerSyncRescue } from '../sync/syncReceivers'
import { formatSyncDate } from '../sync/syncLabels'
import { SYNC_BODY, SYNC_DIALOG, SYNC_FOOTER, SYNC_HEADER, SYNC_HINT, SYNC_OVERLAY, SYNC_PRIMARY, SYNC_SECONDARY, SYNC_TEXT, SYNC_TITLE } from './syncDialogStyles'
import { keepSyncDialogFocus, syncDialogKeyDown, useSyncDialogFocus } from './useSyncDialog'

const TITLE = 'Démarrage de secours'

interface SyncRescueDialogProps {
  rescue: SyncRescue
}

const handleRestore = (): void => answerSyncRescue(true)

const handleKeep = (): void => answerSyncRescue(false)

const handleKeyDown = syncDialogKeyDown()

export function SyncRescueDialog({ rescue }: SyncRescueDialogProps) {
  const restoreRef = useRef<HTMLButtonElement>(null)
  useSyncDialogFocus(restoreRef)

  return (
    <div className={SYNC_OVERLAY} onMouseDown={keepSyncDialogFocus}>
      <div role="alertdialog" aria-label={TITLE} tabIndex={-1} className={`${SYNC_DIALOG} w-[520px]`} onKeyDown={handleKeyDown}>
        <div className={SYNC_HEADER}>
          <h2 className={SYNC_TITLE}>{TITLE}</h2>
        </div>
        <div className={SYNC_BODY}>
          <p className={SYNC_TEXT}>{`Tily ne s’est pas arrêté normalement depuis l’application, le ${formatSyncDate(rescue.at)}, d’une configuration reçue d’un autre PC. La configuration précédente a été sauvegardée juste avant.`}</p>
          <p className={SYNC_HINT}>Aucun terminal n’est lancé tant que vous n’avez pas choisi.</p>
        </div>
        <div className={SYNC_FOOTER}>
          <button type="button" className={SYNC_SECONDARY} onClick={handleKeep}>
            Garder la configuration reçue
          </button>
          <button ref={restoreRef} type="button" className={SYNC_PRIMARY} data-tip="Entrée" onClick={handleRestore}>
            Restaurer la sauvegarde
          </button>
        </div>
      </div>
    </div>
  )
}
