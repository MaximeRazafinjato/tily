import { useRef, useState, type ChangeEvent } from 'react'
import { SyncApplyMode, SyncCategory, type SyncPreview, type SyncPreviewCategory } from '../bridge/syncMessages'
import { acceptSyncPreview, rejectSyncPreview, syncPreviewTitle } from '../sync/syncActions'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_CATEGORY_LABELS } from '../sync/syncWarnings'
import {
  SYNC_BODY,
  SYNC_CHECKBOX,
  SYNC_DIALOG,
  SYNC_FINGERPRINT,
  SYNC_FOOTER,
  SYNC_HEADER,
  SYNC_HINT,
  SYNC_LABEL,
  SYNC_LIST,
  SYNC_LIST_ITEM,
  SYNC_OVERLAY,
  SYNC_PRIMARY,
  SYNC_SECONDARY,
  SYNC_SUBTITLE,
  SYNC_TITLE,
  SYNC_VALUE,
  SYNC_WARNING_TEXT,
} from './syncDialogStyles'
import { SyncPreviewModeChoice } from './SyncPreviewModeChoice'
import { SyncPreviewReceived } from './SyncPreviewReceived'
import { SyncPreviewSession } from './SyncPreviewSession'
import { keepSyncDialogFocus, syncDialogKeyDown, useSyncArmed, useSyncDialogFocus } from './useSyncDialog'

const EMPTY_VALUE = '(vide)'

interface SyncPreviewDialogProps {
  preview: SyncPreview
}

const handleKeyDown = syncDialogKeyDown(rejectSyncPreview)

const shownValue = (value: string | undefined): string => (value === undefined || value === '' ? EMPTY_VALUE : syncVisibleText(value))

const quarantinable = ({ session, notes, addresses }: SyncPreview): boolean => session !== undefined || notes.length > 0 || (addresses?.panes ?? 0) > 0

function SyncPreviewChanges({ category }: { category: SyncPreviewCategory }) {
  if (category.changes.length === 0) {
    return null
  }
  return (
    <ul className={SYNC_LIST}>
      {category.changes.map((change, index) => (
        <li key={`${index}-${change.key}`} className={SYNC_LIST_ITEM}>
          <span className="font-mono text-[11px] break-all text-tily-muted">{syncVisibleText(change.key)}</span>
          <span className={SYNC_VALUE}>{`${shownValue(change.before)} → ${shownValue(change.after)}`}</span>
        </li>
      ))}
      {(category.omitted ?? 0) > 0 && <li className={`${SYNC_LIST_ITEM} ${SYNC_HINT}`}>{`et ${category.omitted} autres`}</li>}
    </ul>
  )
}

export function SyncPreviewDialog({ preview }: SyncPreviewDialogProps) {
  const refuseRef = useRef<HTMLButtonElement>(null)
  const [validate, setValidate] = useState(false)
  const [mode, setMode] = useState(preview.mode)
  const armed = useSyncArmed()
  useSyncDialogFocus(refuseRef)

  const { from, automatic, reinstate, categories, merge, mergeRefused, notes, text, addresses, conflicts, warnings } = preview
  const title = syncPreviewTitle(preview)
  const session = mode === SyncApplyMode.Merge ? merge : preview.session
  const choosable = merge !== undefined || mergeRefused !== undefined
  const canValidate = quarantinable(preview)
  const handleValidateChange = (event: ChangeEvent<HTMLInputElement>) => setValidate(event.target.checked)
  const handleApply = () => {
    if (armed) {
      acceptSyncPreview(canValidate && validate, mode)
    }
  }

  return (
    <div className={SYNC_OVERLAY} onMouseDown={keepSyncDialogFocus}>
      <div role="alertdialog" aria-label={title} tabIndex={-1} className={`${SYNC_DIALOG} w-[640px]`} onKeyDown={handleKeyDown}>
        <div className={SYNC_HEADER}>
          <h2 className={SYNC_TITLE}>{title}</h2>
        </div>
        <div className={SYNC_BODY}>
          <dl className="grid grid-cols-[auto_1fr] items-baseline gap-x-3 gap-y-1">
            <dt className={SYNC_LABEL}>Envoyée par</dt>
            <dd className={`${SYNC_VALUE} font-semibold`}>{syncVisibleText(from.name)}</dd>
            <dt className={SYNC_LABEL}>Empreinte</dt>
            <dd className={SYNC_FINGERPRINT}>{syncVisibleText(from.fingerprint)}</dd>
          </dl>
          {automatic && <p className={SYNC_HINT}>Récupérée automatiquement au démarrage de Tily. Rien n’est appliqué sans votre accord.</p>}
          {reinstate && (
            <p className={SYNC_WARNING_TEXT}>Le Drive n’a rien de plus récent : voici la copie déjà acceptée ou envoyée par ce PC. Ce qui a changé ici depuis sera remplacé.</p>
          )}
          {choosable && <SyncPreviewModeChoice mode={mode} mergeRefused={mergeRefused} onChange={setMode} />}
          {conflicts.length > 0 && (
            <p className={SYNC_WARNING_TEXT}>{`Conflit : vos modifications locales non envoyées (${conflicts.map((category) => SYNC_CATEGORY_LABELS[category]).join(', ')}) ${mode === SyncApplyMode.Merge ? 'seront remplacées, sauf dans les workspaces gardés' : 'seront remplacées'}.`}</p>
          )}
          {categories.map((category) => (
            <section key={category.category} className="flex flex-col gap-2">
              <h3 className={SYNC_SUBTITLE}>{`${SYNC_CATEGORY_LABELS[category.category]} · version ${category.version}`}</h3>
              <SyncPreviewChanges category={category} />
              {category.category === SyncCategory.Session && session && <SyncPreviewSession session={session} />}
            </section>
          ))}
          {session && !categories.some((category) => category.category === SyncCategory.Session) && (
            <section className="flex flex-col gap-2">
              <h3 className={SYNC_SUBTITLE}>{SYNC_CATEGORY_LABELS[SyncCategory.Session]}</h3>
              <SyncPreviewSession session={session} />
            </section>
          )}
          <SyncPreviewReceived notes={notes} text={text} addresses={addresses} />
          {warnings.length > 0 && (
            <ul className="flex list-disc flex-col gap-1 pl-5">
              {warnings.map((warning, index) => (
                <li key={`${index}-${warning}`} className={SYNC_WARNING_TEXT}>
                  {syncVisibleText(warning)}
                </li>
              ))}
            </ul>
          )}
          <p className={SYNC_HINT}>La configuration actuelle est sauvegardée avant d’appliquer, et peut être restaurée depuis Paramètres &gt; Synchronisation.</p>
          {canValidate && (
            <label className={SYNC_CHECKBOX}>
              <input type="checkbox" className="mt-0.5" checked={validate} onChange={handleValidateChange} />
              <span className="flex flex-col gap-0.5">
                <span>Valider ces noms, notes et adresses pour Claude Code</span>
                <span className={SYNC_HINT}>Sans validation, Claude Code voit des libellés neutres et doit demander votre accord pour agir sur ce contenu. Le texte des panes se valide toujours pane par pane.</span>
              </span>
            </label>
          )}
        </div>
        <div className={SYNC_FOOTER}>
          <button ref={refuseRef} type="button" className={SYNC_SECONDARY} data-tip="Entrée ou Échap" onClick={rejectSyncPreview}>
            Refuser
          </button>
          <button type="button" className={SYNC_PRIMARY} aria-disabled={!armed} onClick={handleApply}>
            Appliquer
          </button>
        </div>
      </div>
    </div>
  )
}
