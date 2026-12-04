import type { ChangeEvent } from 'react'
import { useBypassPromptStore } from '../claude/bypassPrompt'

interface BypassPromptChoiceProps {
  checked: boolean
  onChange: (event: ChangeEvent<HTMLInputElement>) => void
}

export function BypassPromptChoice({ checked, onChange }: BypassPromptChoiceProps) {
  const skipped = useBypassPromptStore((state) => state.skipped)
  if (skipped !== false) {
    return null
  }
  return (
    <label data-bypass-prompt="" className="flex cursor-pointer items-start gap-2 rounded border border-tily-line bg-tily-paper px-3 py-2 text-[12px] text-tily-ink-soft">
      <input type="checkbox" className="mt-[2px] accent-tily-green" checked={checked} onChange={onChange} />
      <span>
        Ne plus faire confirmer le mode « Bypass Permissions » par Claude Code. Sinon, chaque Claude lancé en autonomie totale s’arrête sur un avertissement à accepter avant de travailler. Tily écrit
        <span className="text-tily-ink"> skipDangerousModePermissionPrompt </span>
        dans le settings.json de Claude Code, réglage documenté qui vaut pour toutes vos sessions de Claude Code.
      </span>
    </label>
  )
}
