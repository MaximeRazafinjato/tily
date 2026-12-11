import { useRef, useState, type ChangeEvent } from 'react'
import { createPortal } from 'react-dom'
import { useSyncStore } from '../store/syncStore'
import { closeSyncRecoveryKey, copySyncRecoveryKey, saveSyncRecoveryKey } from '../sync/syncActions'
import { formatSyncDate } from '../sync/syncLabels'
import { SYNC_BODY, SYNC_CHECKBOX, SYNC_DIALOG, SYNC_HEADER, SYNC_HINT, SYNC_OVERLAY, SYNC_PRIMARY, SYNC_SECONDARY, SYNC_TEXT, SYNC_TITLE } from './syncDialogStyles'
import { keepSyncDialogFocus, syncDialogKeyDown, useSyncDialogFocus } from './useSyncDialog'

const TITLE = 'Votre clé de secours'
const KEPT_LABEL = 'Je l’ai mise en lieu sûr'
const PRINT_ROOT_ID = 'tily-print-root'
const GROUP_SEPARATOR = '-'
const UNKNOWN_ACCOUNT = 'Compte Google connecté'

interface SyncRecoveryKeyDialogProps {
  recoveryKey: string
}

const handlePrint = (): void => window.print()

export function SyncRecoveryKeyDialog({ recoveryKey }: SyncRecoveryKeyDialogProps) {
  const copyRef = useRef<HTMLButtonElement>(null)
  const [kept, setKept] = useState(false)
  const [createdAt] = useState(() => new Date().toISOString())
  const account = useSyncStore((store) => store.state?.account)
  const savedFile = useSyncStore((store) => store.recoveryKeyFile)
  useSyncDialogFocus(copyRef)

  const groups = recoveryKey.split(GROUP_SEPARATOR)
  const accountName = account?.email ?? account?.name ?? UNKNOWN_ACCOUNT
  const handleKeptChange = (event: ChangeEvent<HTMLInputElement>) => setKept(event.target.checked)
  const handleClose = () => {
    if (kept) {
      closeSyncRecoveryKey()
    }
  }
  const handleKeyDown = syncDialogKeyDown(handleClose)

  return (
    <div className={SYNC_OVERLAY} onMouseDown={keepSyncDialogFocus}>
      <div role="alertdialog" aria-label={TITLE} tabIndex={-1} className={`${SYNC_DIALOG} w-[560px]`} onKeyDown={handleKeyDown}>
        <div className={SYNC_HEADER}>
          <h2 className={SYNC_TITLE}>{TITLE}</h2>
        </div>
        <div className={SYNC_BODY}>
          <p className={SYNC_TEXT}>Elle rétablit l’accès à votre synchronisation si vous perdez tous vos PC. Tily ne l’affichera plus jamais.</p>
          <div className="grid grid-cols-7 gap-x-2 gap-y-2 rounded-md border border-tily-green bg-tily-paper px-4 py-4 font-mono text-[18px] font-semibold tracking-wide text-tily-ink">
            {groups.map((group, index) => (
              <span key={`${index}-${group}`} className="text-center">
                {group}
              </span>
            ))}
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <button ref={copyRef} type="button" className={SYNC_SECONDARY} onClick={copySyncRecoveryKey}>
              Copier
            </button>
            <button type="button" className={SYNC_SECONDARY} onClick={saveSyncRecoveryKey}>
              Télécharger (.txt)
            </button>
            <button type="button" className={SYNC_SECONDARY} onClick={handlePrint}>
              Imprimer
            </button>
          </div>
          <p role="status" className={`text-[12px] break-all empty:hidden ${savedFile?.saved ? 'text-tily-green-deep' : 'text-tily-error'}`}>
            {savedFile?.message}
          </p>
          <p className={SYNC_HINT}>Rangez-la hors de ce PC (coffre de mots de passe, papier, clé USB). Sans elle ni phrase secrète, perdre tous vos PC oblige à repartir de zéro. « Copier » évite l’historique Win + V et le presse-papiers cloud.</p>
        </div>
        <div className="flex items-center justify-between gap-3 border-t border-tily-line px-4 py-3">
          <label className={SYNC_CHECKBOX}>
            <input type="checkbox" className="mt-0.5" checked={kept} onChange={handleKeptChange} />
            <span>{KEPT_LABEL}</span>
          </label>
          <button type="button" className={SYNC_PRIMARY} aria-disabled={!kept} data-tip={kept ? 'Échap' : `Cochez d’abord « ${KEPT_LABEL} »`} onClick={handleClose}>
            Fermer
          </button>
        </div>
      </div>
      {createPortal(
        <div id={PRINT_ROOT_ID}>
          <h1>Clé de secours de la synchronisation Tily</h1>
          <p className="tily-print-key">{groups.join(' ')}</p>
          <p>{`Créée le ${formatSyncDate(createdAt)}`}</p>
          <p>{`Compte : ${accountName}`}</p>
          <p>Conservez cette feuille en lieu sûr : elle permet de lire et de modifier votre configuration synchronisée.</p>
        </div>,
        document.body,
      )}
    </div>
  )
}
