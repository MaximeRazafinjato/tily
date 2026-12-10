import { useRef, useState, type ChangeEvent, type PointerEvent } from 'react'
import { cancelSyncConfirmation, confirmSyncConfirmation } from '../sync/syncActions'
import { SYNC_ERASE_HINT, SYNC_ERASE_OPTION, SYNC_REMOVE_THIS_PC_HINT, SYNC_REMOVE_THIS_PC_OPTION, syncConfirmationText, SyncConfirmationKind, type SyncConfirmation } from '../sync/syncConfirmations'
import { SYNC_BODY, SYNC_CHECKBOX, SYNC_DANGER, SYNC_DIALOG, SYNC_FOOTER, SYNC_HEADER, SYNC_HINT, SYNC_OVERLAY, SYNC_SECONDARY, SYNC_TEXT, SYNC_TITLE } from './syncDialogStyles'
import { syncDialogKeyDown, useSyncDialogFocus } from './useSyncDialog'

interface SyncConfirmDialogProps {
  confirmation: SyncConfirmation
}

const handleKeyDown = syncDialogKeyDown(cancelSyncConfirmation)

export function SyncConfirmDialog({ confirmation }: SyncConfirmDialogProps) {
  const confirmRef = useRef<HTMLButtonElement>(null)
  const [erase, setErase] = useState(false)
  const [removeThisPc, setRemoveThisPc] = useState(false)
  useSyncDialogFocus(confirmRef)

  const { title, message, confirmLabel } = syncConfirmationText(confirmation)
  const disconnecting = confirmation.kind === SyncConfirmationKind.Disconnect
  const handleEraseChange = (event: ChangeEvent<HTMLInputElement>) => setErase(event.target.checked)
  const handleRemoveThisPcChange = (event: ChangeEvent<HTMLInputElement>) => setRemoveThisPc(event.target.checked)
  const handleConfirm = () => confirmSyncConfirmation({ erase, removeThisPc })
  const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget) {
      cancelSyncConfirmation()
    }
  }

  return (
    <div className={SYNC_OVERLAY} onPointerDown={handleBackdropPointerDown}>
      <div role="alertdialog" aria-label={title} tabIndex={-1} className={`${SYNC_DIALOG} w-[520px]`} onKeyDown={handleKeyDown}>
        <div className={SYNC_HEADER}>
          <h2 className={`${SYNC_TITLE} truncate`} data-tip={title}>
            {title}
          </h2>
        </div>
        <div className={SYNC_BODY}>
          <p className={SYNC_TEXT}>{message}</p>
          {disconnecting && (
            <>
              <label className={SYNC_CHECKBOX}>
                <input type="checkbox" className="mt-0.5" checked={erase} onChange={handleEraseChange} />
                <span className="flex flex-col gap-0.5">
                  <span>{SYNC_ERASE_OPTION}</span>
                  <span className={SYNC_HINT}>{SYNC_ERASE_HINT}</span>
                </span>
              </label>
              <label className={SYNC_CHECKBOX}>
                <input type="checkbox" className="mt-0.5" checked={removeThisPc} onChange={handleRemoveThisPcChange} />
                <span className="flex flex-col gap-0.5">
                  <span>{SYNC_REMOVE_THIS_PC_OPTION}</span>
                  <span className={SYNC_HINT}>{SYNC_REMOVE_THIS_PC_HINT}</span>
                </span>
              </label>
            </>
          )}
        </div>
        <div className={SYNC_FOOTER}>
          <button type="button" className={SYNC_SECONDARY} data-tip="Échap" onClick={cancelSyncConfirmation}>
            Annuler
          </button>
          <button ref={confirmRef} type="button" className={SYNC_DANGER} data-tip="Entrée" onClick={handleConfirm}>
            {confirmLabel}
          </button>
        </div>
      </div>
    </div>
  )
}
