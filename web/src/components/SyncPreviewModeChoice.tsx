import { SyncApplyMode } from '../bridge/syncMessages'
import { syncVisibleText } from '../sync/syncVisibleText'
import { SYNC_CARD_TITLE, SYNC_HINT, SYNC_WARNING_TEXT } from './syncDialogStyles'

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
    hint: 'Vos workspaces restent ; seul un workspace de même nom est remplacé.',
  },
  {
    mode: SyncApplyMode.Replace,
    label: 'Remplacer mes workspaces',
    hint: 'La session reçue remplace tous les workspaces de cette fenêtre.',
  },
]

const OPTION = 'flex cursor-pointer items-start gap-2 rounded-md border border-tily-line px-3 py-2 has-checked:border-tily-green has-checked:bg-tily-green-soft/60'

export function SyncPreviewModeChoice({ mode, mergeRefused, onChange }: SyncPreviewModeChoiceProps) {
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className={`${SYNC_CARD_TITLE} mb-2`}>Vos workspaces</legend>
      <div className="grid grid-cols-2 gap-2">
        {MODE_OPTIONS.map((option) => {
          const disabled = option.mode === SyncApplyMode.Merge && mergeRefused !== undefined
          const handleChange = () => onChange(option.mode)
          return (
            <label key={option.mode} className={`${OPTION} ${disabled ? 'cursor-default opacity-60' : ''}`}>
              <input type="radio" name="sync-apply-mode" className="mt-0.5" checked={mode === option.mode} disabled={disabled} onChange={handleChange} />
              <span className="flex flex-col gap-0.5">
                <span className="text-[12px] text-tily-ink">{option.label}</span>
                <span className={SYNC_HINT}>{option.hint}</span>
              </span>
            </label>
          )
        })}
      </div>
      {mergeRefused !== undefined && <p className={SYNC_WARNING_TEXT}>{syncVisibleText(mergeRefused)}</p>}
    </fieldset>
  )
}
