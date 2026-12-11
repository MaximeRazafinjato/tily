import { SyncApplyMode } from '../bridge/syncMessages'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_CHECKBOX, SYNC_HINT, SYNC_SUBTITLE, SYNC_WARNING_TEXT } from './syncDialogStyles'

interface SyncPreviewModeChoiceProps {
  mode: SyncApplyMode
  mergeRefused?: string
  onChange: (mode: SyncApplyMode) => void
}

interface SyncModeOption {
  mode: SyncApplyMode
  label: string
  hint: string
}

const MODE_OPTIONS: SyncModeOption[] = [
  {
    mode: SyncApplyMode.Merge,
    label: 'Ajouter les workspaces reçus',
    hint: 'Vos workspaces restent ouverts ; seuls ceux qui portent le nom d’un workspace reçu sont remplacés par lui.',
  },
  {
    mode: SyncApplyMode.Replace,
    label: 'Remplacer mes workspaces',
    hint: 'Tous vos workspaces de cette fenêtre laissent la place à la session reçue.',
  },
]

export function SyncPreviewModeChoice({ mode, mergeRefused, onChange }: SyncPreviewModeChoiceProps) {
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className={`${SYNC_SUBTITLE} mb-2`}>Workspaces</legend>
      {MODE_OPTIONS.map((option) => {
        const disabled = option.mode === SyncApplyMode.Merge && mergeRefused !== undefined
        const handleChange = () => onChange(option.mode)
        return (
          <label key={option.mode} className={`${SYNC_CHECKBOX} ${disabled ? 'opacity-60' : ''}`}>
            <input type="radio" name="sync-apply-mode" className="mt-0.5" checked={mode === option.mode} disabled={disabled} onChange={handleChange} />
            <span className="flex flex-col gap-0.5">
              <span>{option.label}</span>
              <span className={SYNC_HINT}>{option.hint}</span>
            </span>
          </label>
        )
      })}
      {mergeRefused !== undefined && <p className={SYNC_WARNING_TEXT}>{syncVisibleText(mergeRefused)}</p>}
    </fieldset>
  )
}
