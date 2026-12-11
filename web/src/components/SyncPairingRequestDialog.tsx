import { useRef } from 'react'
import type { SyncPairingRequest } from '../bridge/syncMessages'
import { answerSyncPairing } from '../sync/syncActions'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_BODY, SYNC_DIALOG, SYNC_FINGERPRINT, SYNC_FOOTER, SYNC_HEADER, SYNC_HINT, SYNC_LABEL, SYNC_OVERLAY, SYNC_PRIMARY, SYNC_SECONDARY, SYNC_TEXT, SYNC_TITLE, SYNC_VALUE, SYNC_WARNING_TEXT } from './syncDialogStyles'
import { keepSyncDialogFocus, syncDialogKeyDown, useSyncArmed, useSyncDialogFocus } from './useSyncDialog'

const TITLE = 'Un PC demande à rejoindre la synchronisation'

interface SyncPairingRequestDialogProps {
  request: SyncPairingRequest
}

const handleRefuse = (): void => answerSyncPairing(false)

const handleKeyDown = syncDialogKeyDown(handleRefuse)

export function SyncPairingRequestDialog({ request }: SyncPairingRequestDialogProps) {
  const refuseRef = useRef<HTMLButtonElement>(null)
  const armed = useSyncArmed()
  useSyncDialogFocus(refuseRef)

  const handleAdd = () => {
    if (armed) {
      answerSyncPairing(true)
    }
  }

  return (
    <div className={SYNC_OVERLAY} onMouseDown={keepSyncDialogFocus}>
      <div role="alertdialog" aria-label={TITLE} tabIndex={-1} className={`${SYNC_DIALOG} w-[520px]`} onKeyDown={handleKeyDown}>
        <div className={SYNC_HEADER}>
          <h2 className={SYNC_TITLE}>{TITLE}</h2>
        </div>
        <div className={SYNC_BODY}>
          <p className={SYNC_TEXT}>Un PC a saisi le code d’appairage affiché ici. Ajoutez-le seulement si c’est le vôtre et si son empreinte est identique à celle affichée sur son écran.</p>
          <dl className="grid grid-cols-[auto_1fr] items-baseline gap-x-3 gap-y-2">
            <dt className={SYNC_LABEL}>Nom</dt>
            <dd className={`${SYNC_VALUE} font-semibold`}>{syncVisibleText(request.name)}</dd>
            <dt className={SYNC_LABEL}>Empreinte</dt>
            <dd className={SYNC_FINGERPRINT}>{syncVisibleText(request.fingerprint)}</dd>
          </dl>
          <p className={SYNC_WARNING_TEXT}>Ce PC pourra lire et modifier votre configuration synchronisée.</p>
          <p className={SYNC_HINT}>Le code est désormais invalide, quelle que soit votre réponse.</p>
        </div>
        <div className={SYNC_FOOTER}>
          <button ref={refuseRef} type="button" className={SYNC_SECONDARY} data-tip="Entrée ou Échap" onClick={handleRefuse}>
            Refuser
          </button>
          <button type="button" className={SYNC_PRIMARY} aria-disabled={!armed} onClick={handleAdd}>
            Ajouter
          </button>
        </div>
      </div>
    </div>
  )
}
