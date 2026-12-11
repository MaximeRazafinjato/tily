import type { SyncPreviewCount, SyncPreviewSession as SyncPreviewSessionModel } from '../bridge/syncMessages'
import { SYNC_NAME_KIND_LABELS } from '../sync/syncLabels'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SyncPreviewNames } from './SyncPreviewNames'
import { SYNC_CHIP, SYNC_HINT, SYNC_LABEL, SYNC_LIST, SYNC_LIST_ITEM, SYNC_TEXT, SYNC_VALUE, SYNC_WARNING_TEXT } from './syncDialogStyles'

interface SyncPreviewSessionProps {
  session: SyncPreviewSessionModel
}

interface SyncPreviewStat {
  label: string
  count: SyncPreviewCount
}

const ADDED_CHIP = `${SYNC_CHIP} border-tily-green/50 bg-tily-green-soft text-tily-green-deep`

const REPLACED_CHIP = `${SYNC_CHIP} border-tily-warning/50 text-tily-warning`

const REMOVED_CHIP = `${SYNC_CHIP} border-tily-error/50 text-tily-error`

const plural = (count: number, singular: string, several: string): string => (count === 1 ? singular : several)

const countText = ({ before, after }: SyncPreviewCount): string => (before === after ? `${after}` : `${before} → ${after}`)

export function SyncPreviewSession({ session }: SyncPreviewSessionProps) {
  const { workspaces, tabs, panes, browserPanes, renames, added, removed, replaced, rewrittenPaths, runningPanes, notesKept, detachedWindows } = session
  const stats: SyncPreviewStat[] = [
    { label: 'Workspaces', count: workspaces },
    { label: 'Onglets', count: tabs },
    { label: 'Panes', count: panes },
    { label: 'Navigateurs', count: browserPanes },
  ]
  return (
    <div className="flex flex-col gap-3">
      <dl className="grid grid-cols-4 gap-2">
        {stats.map(({ label, count }) => (
          <div key={label} className="flex flex-col gap-0.5 rounded border border-tily-line bg-tily-panel px-2.5 py-1.5">
            <dt className={SYNC_LABEL}>{label}</dt>
            <dd className="text-[13px] font-semibold text-tily-ink">{countText(count)}</dd>
          </div>
        ))}
      </dl>
      {runningPanes > 0 && <p className={SYNC_WARNING_TEXT}>{`${runningPanes} ${plural(runningPanes, 'pane a un programme en cours, qui sera arrêté', 'panes ont un programme en cours, qui sera arrêté')} : la confirmation suit.`}</p>}
      <SyncPreviewNames title="Ajoutés" names={added} chip={ADDED_CHIP} />
      <SyncPreviewNames title="Remplacés par la version reçue" names={replaced} chip={REPLACED_CHIP} />
      <SyncPreviewNames title="Retirés" names={removed} chip={REMOVED_CHIP} />
      {renames.length > 0 && (
        <div className="flex flex-col gap-1.5">
          <h4 className={SYNC_LABEL}>Renommages</h4>
          <ul className={SYNC_LIST}>
            {renames.map((rename, index) => (
              <li key={`${index}-${rename.kind}`} className={`${SYNC_LIST_ITEM} ${SYNC_VALUE}`}>
                {`${SYNC_NAME_KIND_LABELS[rename.kind]} : « ${syncVisibleText(rename.before)} » → « ${syncVisibleText(rename.after)} »`}
              </li>
            ))}
          </ul>
        </div>
      )}
      {rewrittenPaths.length > 0 && (
        <div className="flex flex-col gap-1.5">
          <h4 className={SYNC_LABEL}>{`${rewrittenPaths.length} ${plural(rewrittenPaths.length, 'dossier reçu remplacé', 'dossiers reçus remplacés')} par votre dossier personnel`}</h4>
          <ul className={SYNC_LIST}>
            {rewrittenPaths.map((path, index) => (
              <li key={`${index}-${path.shown}`} className={SYNC_LIST_ITEM}>
                <span className="font-mono text-[12px] break-all text-tily-ink">{syncVisibleText(path.shown)}</span>
                <span className={SYNC_HINT}>{syncVisibleText(path.reason)}</span>
              </li>
            ))}
          </ul>
        </div>
      )}
      {notesKept > 0 && <p className={SYNC_TEXT}>{`${notesKept} ${plural(notesKept, 'note locale sans workspace correspondant est conservée', 'notes locales sans workspace correspondant sont conservées')} dans la note du workspace actif reçu.`}</p>}
      {detachedWindows > 0 && <p className={SYNC_HINT}>Les onglets des fenêtres détachées ne sont pas modifiés.</p>}
    </div>
  )
}
