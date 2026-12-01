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
  const handleJingleChange = (event: ChangeEvent<HTMLInputElement>) => update({ jingleSound: event.target.checked })
  return (
    <>
      <SettingsField label="Noël" tip="Du 30 novembre au 31 décembre">
        <label className={SETTINGS_CHECKBOX}>
          <input type="checkbox" checked={ambiance.season.enabled} onChange={handleEnabledChange} />
          Activé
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
