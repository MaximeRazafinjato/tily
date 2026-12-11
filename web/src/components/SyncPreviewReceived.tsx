import { SyncCategory, type SyncPreviewAddresses, type SyncPreviewNote, type SyncPreviewText } from '../bridge/syncMessages'
import { formatSyncBytes, SYNC_NOTE_KIND_LABELS } from '../sync/syncLabels'
import { syncVisibleLines, syncVisibleText } from '../sync/syncVisibleText'
import { SyncPreviewDisclosure } from './SyncPreviewDisclosure'
import { SYNC_HINT, SYNC_VALUE } from './syncDialogStyles'

interface SyncPreviewReceivedProps {
  category: SyncCategory
  notes: SyncPreviewNote[]
  text: SyncPreviewText[]
  addresses?: SyncPreviewAddresses
}

const plural = (count: number, singular: string, several: string): string => `${count} ${count === 1 ? singular : several}`

export function SyncPreviewReceived({ category, notes, text, addresses }: SyncPreviewReceivedProps) {
  if (category === SyncCategory.Notes) {
    if (notes.length === 0) {
      return <p className={SYNC_HINT}>Aucune note.</p>
    }
    return (
      <div className="flex flex-col gap-2">
        {notes.map((note, index) => (
          <SyncPreviewDisclosure key={`${index}-${note.kind}-${note.name}`} label={`${SYNC_NOTE_KIND_LABELS[note.kind]} « ${syncVisibleText(note.name)} » · ${note.length} caractères`}>
            {syncVisibleLines(note.text)}
          </SyncPreviewDisclosure>
        ))}
      </div>
    )
  }
  if (category === SyncCategory.Text) {
    if (text.length === 0) {
      return <p className={SYNC_HINT}>Aucun texte.</p>
    }
    return (
      <div className="flex flex-col gap-2">
        <p className={SYNC_HINT}>Dernières lignes de chaque pane, masquées pour Claude Code jusqu’à « Valider le texte » dans le pane.</p>
        {text.map((pane, index) => (
          <SyncPreviewDisclosure key={`${index}-${pane.pane}`} label={`${syncVisibleText(pane.pane)} · ${formatSyncBytes(pane.bytes)}`}>
            {syncVisibleLines(pane.lines)}
          </SyncPreviewDisclosure>
        ))}
      </div>
    )
  }
  if (!addresses || addresses.panes === 0) {
    return <p className={SYNC_HINT}>Aucun pane navigateur.</p>
  }
  return (
    <div className="flex flex-col gap-1">
      <p className={SYNC_VALUE}>{`${plural(addresses.panes, 'pane navigateur', 'panes navigateur')} : ${addresses.hosts.map((host) => syncVisibleText(host)).join(', ')}`}</p>
      <p className={SYNC_HINT}>Chaque adresse ne s’ouvre qu’après un clic sur « Ouvrir » dans l’en-tête de son pane.</p>
    </div>
  )
}
