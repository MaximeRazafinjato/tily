import { useRef, useState, type ChangeEvent } from 'react'
import { createPortal } from 'react-dom'
import { useSyncStore } from '../store/syncStore'
import { closeSyncRecoveryKey, copySyncRecoveryKey } from '../sync/syncActions'
import { formatSyncDate } from '../sync/syncLabels'
import { SYNC_BODY, SYNC_CHECKBOX, SYNC_DIALOG, SYNC_FOOTER, SYNC_HEADER, SYNC_HINT, SYNC_OVERLAY, SYNC_PRIMARY, SYNC_SECONDARY, SYNC_TEXT, SYNC_TITLE, SYNC_WARNING_TEXT } from './syncDialogStyles'
import { keepSyncDialogFocus, syncDialogKeyDown, useSyncDialogFocus } from './useSyncDialog'

const TITLE = 'Votre clé de secours'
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
          <p className={SYNC_TEXT}>Cette clé permet de rejoindre la synchronisation quand aucun autre PC n’est disponible. Tily ne la conserve nulle part : elle ne sera plus jamais affichée.</p>
          <div className="grid grid-cols-7 gap-x-2 gap-y-1.5 rounded border border-tily-line bg-tily-paper px-3 py-3 font-mono text-[15px] text-tily-ink">
            {groups.map((group, index) => (
              <span key={`${index}-${group}`} className="text-center">
                {group}
              </span>
            ))}
          </div>
          <p className={SYNC_WARNING_TEXT}>Imprimez-la ou recopiez-la, puis rangez-la hors de ce PC. Sans elle ni phrase secrète, la perte de tous vos PC oblige à repartir de zéro.</p>
          <p className={SYNC_HINT}>« Copier » la place dans le presse-papiers sans l’historique Win + V ni le presse-papiers cloud.</p>
          <label className={SYNC_CHECKBOX}>
            <input type="checkbox" className="mt-0.5" checked={kept} onChange={handleKeptChange} />
            <span>Je l’ai conservée hors de Tily</span>
          </label>
        </div>
        <div className={SYNC_FOOTER}>
          <button ref={copyRef} type="button" className={SYNC_SECONDARY} onClick={copySyncRecoveryKey}>
            Copier
          </button>
          <button type="button" className={SYNC_SECONDARY} onClick={handlePrint}>
            Imprimer
          </button>
          <button type="button" className={SYNC_PRIMARY} aria-disabled={!kept} data-tip={kept ? 'Échap' : 'Cochez d’abord « Je l’ai conservée hors de Tily »'} onClick={handleClose}>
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
