import { resetAchievements, unlockAllAchievements } from '../achievements/achievementActions'
import { openWrapped, resetSeason, summonSleigh } from '../season/seasonActions'
import { playNewYearFireworks } from '../season/seasonTimers'
import { useUiStore } from '../store/uiStore'
import { SettingsField } from './SettingsField'
import { SettingsPanel } from './SettingsPanel'
import { SETTINGS_ROW, SETTINGS_SECONDARY } from './settingsStyles'

interface AdminSettingsSectionProps {
  title: string
}

const SECTION_TIP = 'Outils d’administration, appliqués aussitôt dans toutes les fenêtres, sans passer par Enregistrer.'
const SEASON_TIP = 'Saison active requise (Ambiance › Noël › Saison : Toujours). Le traîneau et le bilan s’affichent à la fermeture des Paramètres. Remettre à zéro vide season.json : cases, passages et cosmétiques de Noël.'

const handleSleigh = () => {
  useUiStore.getState().closeSettings()
  summonSleigh()
}

const handleWrapped = () => {
  useUiStore.getState().closeSettings()
  openWrapped()
}

const handleFireworks = () => {
  useUiStore.getState().closeSettings()
  playNewYearFireworks()
}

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
      <SettingsField label="Noël" tip={SEASON_TIP}>
        <div className={SETTINGS_ROW}>
          <button type="button" className={SETTINGS_SECONDARY} onClick={handleSleigh}>
            Traîneau
          </button>
          <button type="button" className={SETTINGS_SECONDARY} onClick={handleWrapped}>
            Bilan
          </button>
          <button type="button" className={SETTINGS_SECONDARY} onClick={handleFireworks}>
            Feux d’artifice
          </button>
          <button type="button" className={SETTINGS_SECONDARY} onClick={resetSeason}>
            Remettre à zéro
          </button>
        </div>
      </SettingsField>
    </SettingsPanel>
  )
}
