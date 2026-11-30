import { resetAchievements, unlockAllAchievements } from '../achievements/achievementActions'
import { SettingsField } from './SettingsField'
import { SettingsPanel } from './SettingsPanel'
import { SETTINGS_ROW, SETTINGS_SECONDARY } from './settingsStyles'

interface AdminSettingsSectionProps {
  title: string
}

const SECTION_TIP = 'Outils d’administration, appliqués aussitôt dans toutes les fenêtres, sans passer par Enregistrer.'
const ACHIEVEMENTS_DATA_TIP = 'Agit sur stats.json. Réinitialiser remet les statistiques et les succès à zéro, sauf le compteur de chromatiques, gardé dans shiny.json.'

export function AdminSettingsSection({ title }: AdminSettingsSectionProps) {
  return (
    <SettingsPanel title={title} tip={SECTION_TIP}>
      <SettingsField label="Succès" tip={ACHIEVEMENTS_DATA_TIP}>
        <div className={SETTINGS_ROW}>
          <button type="button" className={SETTINGS_SECONDARY} onClick={unlockAllAchievements}>
            Tout débloquer
          </button>
          <button type="button" className={SETTINGS_SECONDARY} onClick={resetAchievements}>
            Réinitialiser
          </button>
        </div>
      </SettingsField>
    </SettingsPanel>
  )
}
