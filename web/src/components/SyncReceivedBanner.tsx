import { Icon } from './Icon'
import { IconName } from './iconName'

const ICON_SIZE = 11

export function SyncReceivedBanner() {
  return (
    <div role="note" className="flex shrink-0 items-start gap-[8px] rounded border border-tily-line bg-tily-paper px-[10px] py-[6px] text-[11px] leading-[1.45] text-tily-muted">
      <span className="mt-[2px] shrink-0 text-tily-warning">
        <Icon name={IconName.Remote} size={ICON_SIZE} />
      </span>
      <p>
        <strong className="text-tily-warning">Note reçue d’un autre PC</strong> : masquée pour Claude Code jusqu’à votre première modification ou sa validation
        (Paramètres &gt; Synchronisation). Ctrl+Entrée affiche d’abord son texte pour confirmation.
      </p>
    </div>
  )
}
