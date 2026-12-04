import type { ChangeEvent } from 'react'
import type { AmbianceSettings } from '../bridge/appearanceMessages'
import { SnowIntensity, type AmbianceSeason } from '../bridge/seasonMessages'
import { SettingsField } from './SettingsField'
import { SETTINGS_CHECKBOX, SETTINGS_INPUT } from './settingsStyles'

interface AmbianceSeasonFieldsProps {
  ambiance: AmbianceSettings
  onChange: (patch: Partial<AmbianceSettings>) => void
}

const SNOW_LABELS: [SnowIntensity, string][] = [
  [SnowIntensity.Off, 'Aucune'],
  [SnowIntensity.VeryLight, 'Très légère'],
  [SnowIntensity.Flakes, 'Légère'],
  [SnowIntensity.Normal, 'Normale'],
]

export function AmbianceSeasonFields({ ambiance, onChange }: AmbianceSeasonFieldsProps) {
  const update = (patch: Partial<AmbianceSeason>) => onChange({ season: { ...ambiance.season, ...patch } })
  const handleEnabledChange = (event: ChangeEvent<HTMLInputElement>) => update({ enabled: event.target.checked })
  const handleSnowChange = (event: ChangeEvent<HTMLSelectElement>) => update({ snow: event.target.value as SnowIntensity })
  const handleGarlandChange = (event: ChangeEvent<HTMLInputElement>) => update({ garland: event.target.checked })
  const handleWinterCompanionsChange = (event: ChangeEvent<HTMLInputElement>) => update({ winterCompanions: event.target.checked })
  const handleJingleChange = (event: ChangeEvent<HTMLInputElement>) => update({ jingleSound: event.target.checked })
  return (
    <>
      <SettingsField label="Noël" tip="Du 30 novembre au 31 décembre">
        <label className={SETTINGS_CHECKBOX}>
          <input type="checkbox" checked={ambiance.season.enabled} onChange={handleEnabledChange} />
          Activé
        </label>
      </SettingsField>
      <SettingsField label="Guirlande" tip="Dans l’en-tête">
        <label className={SETTINGS_CHECKBOX}>
          <input type="checkbox" checked={ambiance.season.garland} disabled={!ambiance.season.enabled} onChange={handleGarlandChange} />
          Affichée
        </label>
      </SettingsField>
      <SettingsField label="Compagnons" tip="Barbe, lutins, gel et boules de neige">
        <label className={SETTINGS_CHECKBOX}>
          <input type="checkbox" checked={ambiance.season.winterCompanions} disabled={!ambiance.season.enabled} onChange={handleWinterCompanionsChange} />
          En hiver
        </label>
      </SettingsField>
      <SettingsField label="Neige">
        <select className={SETTINGS_INPUT} aria-label="Neige" value={ambiance.season.snow} onChange={handleSnowChange}>
          {SNOW_LABELS.map(([snow, label]) => (
            <option key={snow} value={snow}>
              {label}
            </option>
          ))}
        </select>
      </SettingsField>
      <SettingsField label="Grelots" tip="Son de grelots quand un agent attend">
        <label className={SETTINGS_CHECKBOX}>
          <input type="checkbox" checked={ambiance.season.jingleSound} onChange={handleJingleChange} />
          Activés
        </label>
      </SettingsField>
    </>
  )
}
