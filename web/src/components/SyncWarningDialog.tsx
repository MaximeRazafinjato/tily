import { useRef, type PointerEvent } from 'react'
import { SyncCategory } from '../bridge/syncMessages'
import { useSyncStore } from '../store/syncStore'
import { confirmSyncWarning, dismissSyncWarning } from '../sync/syncActions'
import { SYNC_ACTIVATION_WARNING, syncActivationContents, syncWarningParagraphs, SyncWarningKind, type SyncWarningRequest } from '../sync/syncWarnings'
import { SYNC_BODY, SYNC_DIALOG, SYNC_FOOTER, SYNC_HEADER, SYNC_OVERLAY, SYNC_PRIMARY, SYNC_SECONDARY, SYNC_TEXT, SYNC_TITLE, SYNC_WARNING_TEXT } from './syncDialogStyles'
import { syncDialogKeyDown, useSyncDialogFocus } from './useSyncDialog'

const ACTIVATION_TITLE = 'Activer la synchronisation ?'
const CATEGORIES_TITLE = 'Synchroniser ces données ?'
const ACTIVATION_LABEL = 'Activer'
const CATEGORIES_LABEL = 'Confirmer'

const NO_CATEGORIES: Record<SyncCategory, boolean> = {
  [SyncCategory.Preferences]: false,
  [SyncCategory.Shortcuts]: false,
  [SyncCategory.Session]: false,
  [SyncCategory.Addresses]: false,
  [SyncCategory.Notes]: false,
  [SyncCategory.Text]: false,
}

interface SyncWarningDialogProps {
  warning: SyncWarningRequest
}

const handleKeyDown = syncDialogKeyDown(dismissSyncWarning)

export function SyncWarningDialog({ warning }: SyncWarningDialogProps) {
  const confirmRef = useRef<HTMLButtonElement>(null)
  const previous = useSyncStore((store) => store.state?.categories ?? NO_CATEGORIES)
  useSyncDialogFocus(confirmRef)

  const activation = warning.kind === SyncWarningKind.Activation
  const title = activation ? ACTIVATION_TITLE : CATEGORIES_TITLE
  const contents = activation ? syncActivationContents(warning.categories) : []
  const paragraphs = syncWarningParagraphs(warning, previous)
  const notices = activation ? paragraphs.slice(1 + contents.length) : paragraphs

  const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget) {
      dismissSyncWarning()
    }
  }

  return (
    <div className={SYNC_OVERLAY} onPointerDown={handleBackdropPointerDown}>
      <div role="alertdialog" aria-label={title} tabIndex={-1} className={`${SYNC_DIALOG} w-[560px]`} onKeyDown={handleKeyDown}>
        <div className={SYNC_HEADER}>
          <h2 className={SYNC_TITLE}>{title}</h2>
        </div>
        <div className={SYNC_BODY}>
          {activation && <p className={SYNC_TEXT}>{SYNC_ACTIVATION_WARNING}</p>}
          {contents.length > 0 && (
            <ul className="flex list-disc flex-col gap-1 pl-5">
              {contents.map((content) => (
                <li key={content} className={SYNC_TEXT}>
                  {content}
                </li>
              ))}
            </ul>
          )}
          {notices.map((paragraph) => (
            <p key={paragraph} className={SYNC_WARNING_TEXT}>
              {paragraph}
            </p>
          ))}
        </div>
        <div className={SYNC_FOOTER}>
          <button type="button" className={SYNC_SECONDARY} data-tip="Échap" onClick={dismissSyncWarning}>
            Annuler
          </button>
          <button ref={confirmRef} type="button" className={SYNC_PRIMARY} data-tip="Entrée" onClick={confirmSyncWarning}>
            {activation ? ACTIVATION_LABEL : CATEGORIES_LABEL}
          </button>
        </div>
      </div>
    </div>
  )
}
