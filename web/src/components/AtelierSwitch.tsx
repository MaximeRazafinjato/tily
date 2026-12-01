import { closeAtelierScreen, openAtelierScreen } from '../atelier/missionActions'
import { Command } from '../keyboard/commands'
import { useShortcutTip } from '../keyboard/shortcutLabels'
import { useAtelierStore } from '../store/atelierStore'

const SEGMENT = 'cursor-pointer px-[10px] py-[2px] text-[12px]'
const ON = `${SEGMENT} bg-tily-green-soft text-tily-green-deep`
const OFF = `${SEGMENT} text-tily-ink-soft hover:bg-tily-green-hover`

export function AtelierSwitch() {
  const open = useAtelierStore((state) => state.screenOpen)
  const atelierTip = useShortcutTip('Écran Atelier : missions d’agents', Command.AtelierScreen)
  return (
    <span role="group" aria-label="Écran affiché" className="mr-2 flex shrink-0 overflow-hidden rounded-md border border-tily-line">
      <button type="button" aria-pressed={!open} className={open ? OFF : ON} data-tip="Workspaces et terminaux" onClick={closeAtelierScreen}>
        Terminaux
      </button>
      <button type="button" aria-pressed={open} className={open ? ON : OFF} data-tip={atelierTip} onClick={openAtelierScreen}>
        Atelier
      </button>
    </span>
  )
}
