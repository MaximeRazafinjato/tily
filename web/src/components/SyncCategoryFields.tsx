import type { ChangeEvent } from 'react'
import { SyncCategory, SyncMode } from '../bridge/syncMessages'
import { changeSyncCategories, setSyncMode } from '../sync/syncActions'
import { effectiveSyncCategories, SYNC_CATEGORIES, SYNC_CATEGORY_CONTENTS, SYNC_CATEGORY_LABELS, syncCategoryDisabled } from '../sync/syncWarnings'
import { SettingsField } from './SettingsField'
import { SETTINGS_CHECKBOX } from './settingsStyles'

interface SyncCategoryFieldsProps {
  categories: Record<SyncCategory, boolean>
  mode?: SyncMode
}

const MODE_TIP =
  'Manuel : rien ne part ni n’arrive sans un clic sur Envoyer ou Récupérer. Automatique : envoi 30 secondes après un changement de structure ou de réglages, récupération au démarrage, toujours avec un aperçu à confirmer. Ce choix ne vaut que pour ce PC.'
const CATEGORIES_TIP = 'Choisies pour ce PC seulement : une catégorie décochée n’est ni envoyée ni reçue ici.'
const SESSION_REQUIRED = 'Nécessite la catégorie Session.'
const MODE_LABELS: Record<SyncMode, string> = {
  [SyncMode.Manual]: 'Manuel',
  [SyncMode.Automatic]: 'Automatique',
}
const MODES = [SyncMode.Manual, SyncMode.Automatic]

export function SyncCategoryFields({ categories, mode }: SyncCategoryFieldsProps) {
  const effective = effectiveSyncCategories(categories)

  return (
    <>
      {mode && (
        <SettingsField label="Mode" tip={MODE_TIP}>
          <span className="flex items-center gap-4">
            {MODES.map((candidate) => {
              const handleChange = () => setSyncMode(candidate)
              return (
                <label key={candidate} className={SETTINGS_CHECKBOX}>
                  <input type="radio" name="sync-mode" checked={mode === candidate} onChange={handleChange} />
                  {MODE_LABELS[candidate]}
                </label>
              )
            })}
          </span>
        </SettingsField>
      )}
      <SettingsField label="Catégories" tip={CATEGORIES_TIP}>
        {SYNC_CATEGORIES.map((category) => {
          const disabled = syncCategoryDisabled(category, categories)
          const handleChange = (event: ChangeEvent<HTMLInputElement>) => changeSyncCategories({ ...categories, [category]: event.target.checked })
          return (
            <label key={category} className={`${SETTINGS_CHECKBOX} ${disabled ? 'opacity-60' : ''}`} data-tip={disabled ? SESSION_REQUIRED : SYNC_CATEGORY_CONTENTS[category]}>
              <input type="checkbox" checked={effective[category]} disabled={disabled} onChange={handleChange} />
              {SYNC_CATEGORY_LABELS[category]}
            </label>
          )
        })}
      </SettingsField>
    </>
  )
}
