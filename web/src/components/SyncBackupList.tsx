import type { SyncBackup } from '../bridge/syncMessages'
import { askSyncConfirmation } from '../sync/syncActions'
import { SyncConfirmationKind } from '../sync/syncConfirmations'
import { formatSyncDate } from '../sync/syncLabels'
import { SYNC_CATEGORY_LABELS } from '../sync/syncWarnings'
import { SettingsField } from './SettingsField'
import { SETTINGS_HINT, SETTINGS_LABEL } from './settingsStyles'
import { SYNC_SECONDARY } from './syncDialogStyles'

interface SyncBackupListProps {
  backups: SyncBackup[]
  busy: boolean
}

const TIP = 'Les 10 dernières configurations de ce PC, sauvegardées avant chaque application d’une configuration reçue et chaque restauration. Restaurer remplace réglages et session, après une nouvelle sauvegarde de la configuration actuelle.'
const TEXT_OMITTED = 'Texte des panes non sauvegardé : trop volumineux.'

const detailOf = ({ reason, categories }: SyncBackup): string => {
  const labels = categories.map((category) => SYNC_CATEGORY_LABELS[category]).join(', ')
  return labels.length > 0 ? `${reason} · ${labels}` : reason
}

export function SyncBackupList({ backups, busy }: SyncBackupListProps) {
  return (
    <SettingsField label="Configurations sauvegardées" tip={TIP}>
      {backups.length === 0 && <span className={SETTINGS_HINT}>Aucune.</span>}
      {backups.map((backup) => {
        const handleRestore = () => askSyncConfirmation({ kind: SyncConfirmationKind.Restore, id: backup.id })
        return (
          <span key={backup.id} className="flex items-center gap-2">
            <span className="flex min-w-0 flex-1 flex-col">
              <span className={SETTINGS_LABEL}>{formatSyncDate(backup.at)}</span>
              <span className={`${SETTINGS_HINT} truncate`}>{detailOf(backup)}</span>
              {backup.textOmitted && <span className={SETTINGS_HINT}>{TEXT_OMITTED}</span>}
            </span>
            <button type="button" className={SYNC_SECONDARY} aria-disabled={busy} onClick={busy ? undefined : handleRestore}>
              Restaurer
            </button>
          </span>
        )
      })}
    </SettingsField>
  )
}
