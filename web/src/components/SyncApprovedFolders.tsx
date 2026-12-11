import { folderName } from '../model/session'
import { forgetSyncFolder, pickSyncFolder } from '../sync/syncActions'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { SettingsField } from './SettingsField'
import { SETTINGS_HINT, SETTINGS_ICON_BUTTON, SETTINGS_LABEL } from './settingsStyles'

interface SyncApprovedFoldersProps {
  folders: string[]
}

const TIP =
  'Un dossier de pane reçu n’est gardé que s’il existe sur un disque local, sous une racine de projets ou un dossier approuvé ici, hors Téléchargements, dossiers temporaires et dossiers synchronisés par un cloud ; sinon le pane s’ouvre dans votre dossier personnel. Les dossiers envoyés suivent la même règle.'
const ADD = 'Approuver un dossier'

export function SyncApprovedFolders({ folders }: SyncApprovedFoldersProps) {
  return (
    <SettingsField label="Dossiers approuvés" tip={TIP}>
      {folders.map((folder) => {
        const remove = `Retirer ${folder}`
        const handleRemove = () => forgetSyncFolder(folder)
        return (
          <span key={folder} className="flex items-center gap-2">
            <span className={`${SETTINGS_LABEL} shrink-0`}>{folderName(folder)}</span>
            <span className={`${SETTINGS_HINT} min-w-0 flex-1 truncate`}>{folder}</span>
            <button type="button" className={SETTINGS_ICON_BUTTON} aria-label={remove} data-tip={remove} onClick={handleRemove}>
              <Icon name={IconName.Close} />
            </button>
          </span>
        )
      })}
      <span className="flex items-center gap-2">
        <span className={`${SETTINGS_HINT} min-w-0 flex-1`}>{folders.length === 0 ? 'Aucun : seules vos racines de projets.' : ''}</span>
        <button type="button" className={SETTINGS_ICON_BUTTON} aria-label={ADD} data-tip={ADD} onClick={pickSyncFolder}>
          <Icon name={IconName.Plus} />
        </button>
      </span>
    </SettingsField>
  )
}
