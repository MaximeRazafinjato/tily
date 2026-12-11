import { useRef, useState, type ChangeEvent } from 'react'
import { SyncApplyMode, SyncCategory, type SyncPreview } from '../bridge/syncMessages'
import { acceptSyncPreview, rejectSyncPreview, syncPreviewTitle } from '../sync/syncActions'
import { syncPreviewSections, type SyncPreviewSectionModel } from '../sync/syncPreviewSections'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_CATEGORY_LABELS } from '../sync/syncWarnings'
import {
  SYNC_CALLOUT_WARNING,
  SYNC_CHECKBOX,
  SYNC_DIALOG,
  SYNC_HINT,
  SYNC_LIST,
  SYNC_LIST_ITEM,
  SYNC_OVERLAY,
  SYNC_PRIMARY,
  SYNC_SECONDARY,
  SYNC_TITLE,
  SYNC_VALUE,
} from './syncDialogStyles'
import { SyncPreviewCard } from './SyncPreviewCard'
import { SyncPreviewModeChoice } from './SyncPreviewModeChoice'
import { SyncPreviewReceived } from './SyncPreviewReceived'
import { SyncPreviewSession } from './SyncPreviewSession'
import { keepSyncDialogFocus, syncDialogKeyDown, useSyncArmed, useSyncDialogFocus } from './useSyncDialog'

const EMPTY_VALUE = '(vide)'

const RECEIVED_CATEGORIES = new Set([SyncCategory.Notes, SyncCategory.Text, SyncCategory.Addresses])

interface SyncPreviewDialogProps {
  preview: SyncPreview
}

const handleKeyDown = syncDialogKeyDown(rejectSyncPreview)

const shownValue = (value: string | undefined): string => (value === undefined || value === '' ? EMPTY_VALUE : syncVisibleText(value))

const quarantinable = ({ session, notes, addresses }: SyncPreview): boolean => session !== undefined || notes.length > 0 || (addresses?.panes ?? 0) > 0

function SyncPreviewChanges({ section: { changes, omitted } }: { section: SyncPreviewSectionModel }) {
  if (changes.length === 0) {
    return <p className={SYNC_HINT}>Aucun changement.</p>
  }
  return (
    <ul className={SYNC_LIST}>
      {changes.map((change, index) => (
        <li key={`${index}-${change.key}`} className={SYNC_LIST_ITEM}>
          <span className="font-mono text-[11px] break-all text-tily-muted">{syncVisibleText(change.key)}</span>
          <span className={SYNC_VALUE}>{`${shownValue(change.before)} → ${shownValue(change.after)}`}</span>
        </li>
      ))}
      {(omitted ?? 0) > 0 && <li className={`${SYNC_LIST_ITEM} ${SYNC_HINT}`}>{`et ${omitted} autres`}</li>}
    </ul>
  )
}

export function SyncPreviewDialog({ preview }: SyncPreviewDialogProps) {
  const refuseRef = useRef<HTMLButtonElement>(null)
  const [validate, setValidate] = useState(false)
  const [mode, setMode] = useState(preview.mode)
  const armed = useSyncArmed()
  useSyncDialogFocus(refuseRef)

  const { from, automatic, reinstate, merge, mergeRefused, notes, text, addresses, conflicts, warnings } = preview
  const title = syncPreviewTitle(preview)
  const session = mode === SyncApplyMode.Merge ? merge : preview.session
  const sections = syncPreviewSections(preview, session)
  const choosable = merge !== undefined || mergeRefused !== undefined
  const canValidate = quarantinable(preview)
  const handleValidateChange = (event: ChangeEvent<HTMLInputElement>) => setValidate(event.target.checked)
  const handleApply = () => {
    if (armed) {
      acceptSyncPreview(canValidate && validate, mode)
    }
  }

  const renderSection = (section: SyncPreviewSectionModel) => {
    if (section.category === SyncCategory.Session) {
      return session ? <SyncPreviewSession session={session} /> : <SyncPreviewChanges section={section} />
    }
    if (RECEIVED_CATEGORIES.has(section.category)) {
      return <SyncPreviewReceived category={section.category} notes={notes} text={text} addresses={addresses} />
    }
    return <SyncPreviewChanges section={section} />
  }

  return (
    <div className={SYNC_OVERLAY} onMouseDown={keepSyncDialogFocus}>
      <div role="alertdialog" aria-label={title} tabIndex={-1} className={`${SYNC_DIALOG} w-[640px]`} onKeyDown={handleKeyDown}>
        <div className="flex flex-col gap-1 border-b border-tily-line px-4 py-3">
          <h2 className={SYNC_TITLE}>{title}</h2>
          <p className={SYNC_HINT}>
            {'Envoyée par '}
            <span className="font-semibold text-tily-ink">{syncVisibleText(from.name)}</span>
            {' · empreinte '}
            <span className="font-mono break-all">{syncVisibleText(from.fingerprint)}</span>
          </p>
        </div>
        <div className="flex min-h-0 flex-1 flex-col gap-4 overflow-y-auto px-4 py-4">
          {reinstate && <p className={SYNC_CALLOUT_WARNING}>Le Drive n’a rien de plus récent : voici la dernière copie synchronisée. Ce qui a changé sur ce PC depuis sera remplacé.</p>}
          {automatic && <p className={SYNC_HINT}>Récupérée automatiquement au démarrage de Tily. Rien n’est appliqué sans votre accord.</p>}
          {conflicts.length > 0 && (
            <p className={SYNC_CALLOUT_WARNING}>{`Conflit : vos modifications locales non envoyées (${conflicts.map((category) => SYNC_CATEGORY_LABELS[category]).join(', ')}) ${mode === SyncApplyMode.Merge ? 'seront remplacées, sauf dans les workspaces gardés' : 'seront remplacées'}.`}</p>
          )}
          {warnings.length > 0 && (
            <ul className={`${SYNC_CALLOUT_WARNING} flex list-disc flex-col gap-1 pl-7`}>
              {warnings.map((warning, index) => (
                <li key={`${index}-${warning}`}>{syncVisibleText(warning)}</li>
              ))}
            </ul>
          )}
          {choosable && <SyncPreviewModeChoice mode={mode} mergeRefused={mergeRefused} onChange={setMode} />}
          {sections.map((section) => (
            <SyncPreviewCard key={section.category} title={SYNC_CATEGORY_LABELS[section.category]} version={section.version}>
              {renderSection(section)}
            </SyncPreviewCard>
          ))}
          {canValidate && (
            <label className={SYNC_CHECKBOX}>
              <input type="checkbox" className="mt-0.5" checked={validate} onChange={handleValidateChange} />
              <span className="flex flex-col gap-0.5">
                <span>Valider ces noms, notes et adresses pour Claude Code</span>
                <span className={SYNC_HINT}>Sinon Claude Code voit des libellés neutres et demande votre accord avant d’y toucher. Le texte des panes se valide pane par pane.</span>
              </span>
            </label>
          )}
        </div>
        <div className="flex items-center justify-between gap-3 border-t border-tily-line px-4 py-3">
          <p className={SYNC_HINT}>Sauvegarde de votre configuration avant d’appliquer, restaurable dans Paramètres.</p>
          <div className="flex shrink-0 items-center gap-2">
            <button ref={refuseRef} type="button" className={SYNC_SECONDARY} data-tip="Entrée ou Échap" onClick={rejectSyncPreview}>
              Refuser
            </button>
            <button type="button" className={SYNC_PRIMARY} aria-disabled={!armed} onClick={handleApply}>
              Appliquer
            </button>
          </div>
        </div>
      </div>
    </div>
  )
}
