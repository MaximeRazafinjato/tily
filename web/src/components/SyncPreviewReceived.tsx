import type { SyncPreviewAddresses, SyncPreviewNote, SyncPreviewText } from '../bridge/syncMessages'
import { formatSyncBytes, SYNC_NOTE_KIND_LABELS } from '../sync/syncLabels'
import { syncVisibleLines, syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_HINT, SYNC_LABEL, SYNC_RECEIVED_TEXT, SYNC_SUBTITLE, SYNC_VALUE } from './syncDialogStyles'

interface SyncPreviewReceivedProps {
  notes: SyncPreviewNote[]
  text: SyncPreviewText[]
  addresses?: SyncPreviewAddresses
}

export function SyncPreviewReceived({ notes, text, addresses }: SyncPreviewReceivedProps) {
  return (
    <>
      {notes.length > 0 && (
        <section className="flex flex-col gap-2">
          <h3 className={SYNC_SUBTITLE}>Notes reçues</h3>
          {notes.map((note, index) => (
            <div key={`${index}-${note.kind}-${note.name}`} className="flex flex-col gap-1">
              <span className={SYNC_LABEL}>{`${SYNC_NOTE_KIND_LABELS[note.kind]} « ${syncVisibleText(note.name)} » · ${note.length} caractères`}</span>
              <pre className={SYNC_RECEIVED_TEXT}>
                {syncVisibleLines(note.text)}
              </pre>
            </div>
          ))}
        </section>
      )}
      {text.length > 0 && (
        <section className="flex flex-col gap-2">
          <h3 className={SYNC_SUBTITLE}>Texte des panes</h3>
          <p className={SYNC_HINT}>Dernières lignes de chaque pane. Ce texte reste masqué pour Claude Code jusqu’à « Valider le texte » dans le pane concerné.</p>
          {text.map((pane, index) => (
            <div key={`${index}-${pane.pane}`} className="flex flex-col gap-1">
              <span className={SYNC_LABEL}>{`${syncVisibleText(pane.pane)} · ${formatSyncBytes(pane.bytes)}`}</span>
              <pre className={SYNC_RECEIVED_TEXT}>
                {syncVisibleLines(pane.lines)}
              </pre>
            </div>
          ))}
        </section>
      )}
      {addresses && addresses.panes > 0 && (
        <section className="flex flex-col gap-1">
          <h3 className={SYNC_SUBTITLE}>Adresses</h3>
          <p className={SYNC_VALUE}>{`${addresses.panes} ${addresses.panes === 1 ? 'pane navigateur' : 'panes navigateur'} : ${addresses.hosts.map((host) => syncVisibleText(host)).join(', ')}`}</p>
          <p className={SYNC_HINT}>Chaque adresse ne s’ouvre qu’après un clic sur « Ouvrir » dans l’en-tête de son pane.</p>
        </section>
      )}
    </>
  )
}
