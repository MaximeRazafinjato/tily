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
    <label
      data-bypass-prompt=""
      data-tip="Sinon, chaque Claude en autonomie totale s’arrête sur un avertissement à accepter. Tily écrit skipDangerousModePermissionPrompt dans le settings.json de Claude Code, réglage documenté valable pour toutes vos sessions."
      className="flex cursor-pointer items-start gap-2 rounded border border-tily-line bg-tily-paper px-3 py-2 text-[12px] text-tily-ink-soft"
    >
      <input type="checkbox" className="mt-[2px] accent-tily-green" checked={checked} onChange={onChange} />
      <span>Ne plus faire confirmer le mode « Bypass Permissions » par Claude Code</span>
    </label>
  )
}
