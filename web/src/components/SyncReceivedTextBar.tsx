import { SyncReleaseKind } from '../bridge/syncMessages'
import { releaseSyncQuarantine } from '../sync/syncActions'
import { focusPane } from '../terminal/terminalActions'
import { Icon } from './Icon'
import { IconName } from './iconName'

interface SyncReceivedTextBarProps {
  paneId: string
}

const ICON_SIZE = 10
const MESSAGE = 'Texte restauré depuis un autre PC, masqué pour Claude Code.'
const VALIDATE_TIP = 'Claude Code pourra lire ce texte restauré avec tily_read_pane'

export function SyncReceivedTextBar({ paneId }: SyncReceivedTextBarProps) {
  const handleValidate = () => {
    releaseSyncQuarantine(SyncReleaseKind.PaneText, paneId)
    focusPane(paneId)
  }

  return (
    <div role="note" className="flex min-w-0 items-center gap-[6px] border-t border-tily-line bg-tily-paper px-2 py-[3px] text-[11px] text-tily-muted select-none">
      <span className="shrink-0 text-tily-warning">
        <Icon name={IconName.Remote} size={ICON_SIZE} />
      </span>
      <span className="min-w-0 flex-1 truncate">{MESSAGE}</span>
      <button type="button" className="shrink-0 cursor-pointer rounded border border-tily-line px-2 py-px text-tily-ink hover:bg-tily-green-hover" data-tip={VALIDATE_TIP} onClick={handleValidate}>
        Valider le texte
      </button>
    </div>
  )
}
