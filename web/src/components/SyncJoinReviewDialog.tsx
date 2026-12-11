import { useRef } from 'react'
import type { SyncJoinReview } from '../bridge/syncMessages'
import { answerSyncJoinReview } from '../sync/syncActions'
import { formatSyncDate, SYNC_JOIN_METHOD_LABELS } from '../sync/syncLabels'
import { syncVisibleText } from '../sync/syncVisibleText'
import {
  SYNC_BODY,
  SYNC_DIALOG,
  SYNC_FINGERPRINT,
  SYNC_FOOTER,
  SYNC_HEADER,
  SYNC_HINT,
  SYNC_LIST,
  SYNC_LIST_ITEM,
  SYNC_OVERLAY,
  SYNC_PRIMARY,
  SYNC_SECONDARY,
  SYNC_SUBTITLE,
  SYNC_TEXT,
  SYNC_TITLE,
  SYNC_WARNING_TEXT,
} from './syncDialogStyles'
import { keepSyncDialogFocus, syncDialogKeyDown, useSyncArmed, useSyncDialogFocus } from './useSyncDialog'

const TITLE = 'Rejoindre la synchronisation ?'

interface SyncJoinReviewDialogProps {
  review: SyncJoinReview
}

const handleCancel = (): void => answerSyncJoinReview(false)

const handleKeyDown = syncDialogKeyDown(handleCancel)

export function SyncJoinReviewDialog({ review }: SyncJoinReviewDialogProps) {
  const cancelRef = useRef<HTMLButtonElement>(null)
  const armed = useSyncArmed()
  useSyncDialogFocus(cancelRef)

  const handleJoin = () => {
    if (armed) {
      answerSyncJoinReview(true)
    }
  }

  return (
    <div className={SYNC_OVERLAY} onMouseDown={keepSyncDialogFocus}>
      <div role="alertdialog" aria-label={TITLE} tabIndex={-1} className={`${SYNC_DIALOG} w-[560px]`} onKeyDown={handleKeyDown}>
        <div className={SYNC_HEADER}>
          <h2 className={SYNC_TITLE}>{TITLE}</h2>
        </div>
        <div className={SYNC_BODY}>
          <p className={SYNC_TEXT}>{`Votre ${SYNC_JOIN_METHOD_LABELS[review.method]} est correcte. Ce compte est synchronisé avec ces PC :`}</p>
          <ul className={SYNC_LIST}>
            {review.devices.map((device) => (
              <li key={device.id} className={SYNC_LIST_ITEM}>
                <span className="truncate text-[12px] font-semibold text-tily-ink">{syncVisibleText(device.name)}</span>
                <span className={SYNC_FINGERPRINT}>{syncVisibleText(device.fingerprint)}</span>
                <span className={SYNC_HINT}>{`Ajouté le ${formatSyncDate(device.addedAt)}${device.method ? ` par ${SYNC_JOIN_METHOD_LABELS[device.method]}` : ''}`}</span>
              </li>
            ))}
          </ul>
          {review.removals.length > 0 && (
            <>
              <h3 className={SYNC_SUBTITLE}>Retraits</h3>
              <ul className={SYNC_LIST}>
                {review.removals.map((removal, index) => (
                  <li key={`${index}-${removal.at}`} className={SYNC_LIST_ITEM}>
                    <span className="truncate text-[12px] text-tily-ink">{syncVisibleText(removal.name)}</span>
                    <span className={SYNC_HINT}>{`Retiré le ${formatSyncDate(removal.at)}`}</span>
                  </li>
                ))}
              </ul>
            </>
          )}
          <p className={SYNC_WARNING_TEXT}>Vérifiez qu’aucun PC inconnu ou retiré n’y figure. Ce PC sera ajouté à la liste et les autres PC en seront avertis.</p>
        </div>
        <div className={SYNC_FOOTER}>
          <button ref={cancelRef} type="button" className={SYNC_SECONDARY} data-tip="Entrée ou Échap" onClick={handleCancel}>
            Annuler
          </button>
          <button type="button" className={SYNC_PRIMARY} aria-disabled={!armed} onClick={handleJoin}>
            Rejoindre
          </button>
        </div>
      </div>
    </div>
  )
}
