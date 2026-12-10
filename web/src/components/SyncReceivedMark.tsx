import { panesOf, type Tab, type Workspace } from '../model/session'
import { useSessionStore } from '../store/sessionStore'
import { useSyncStore } from '../store/syncStore'
import { noteQuarantined, paneTextQuarantined, paneUrlQuarantined, SyncNoteKind, tabQuarantined, type SyncQuarantine } from '../sync/syncQuarantine'
import { Icon } from './Icon'
import { IconName } from './iconName'

interface SyncReceivedMarkProps {
  workspaceId: string
  tab: Tab
}

const ICON_SIZE = 10
const LABEL = 'Contenu reçu d’un autre PC, non validé'

const receivedPartsOf = (tab: Tab, workspace: Workspace, quarantine: SyncQuarantine): string[] => {
  const groupId = workspace.group
  const panes = panesOf(tab.tree)
  const parts: [boolean, string][] = [
    [quarantine.tabs.includes(tab.id), 'nom de l’onglet'],
    [quarantine.workspaces.includes(workspace.id), 'nom du workspace'],
    [groupId !== undefined && quarantine.groups.includes(groupId), 'nom du groupe'],
    [noteQuarantined(SyncNoteKind.Workspace, workspace.id, quarantine), 'note du workspace'],
    [groupId !== undefined && noteQuarantined(SyncNoteKind.Group, groupId, quarantine), 'note du groupe'],
    [panes.some((pane) => paneTextQuarantined(pane.id, quarantine)), 'texte restauré'],
    [panes.some((pane) => paneUrlQuarantined(pane.id, quarantine)), 'adresse de navigateur'],
  ]
  return parts.filter(([received]) => received).map(([, part]) => part)
}

const receivedTipOf = (tab: Tab, workspace: Workspace | undefined, quarantine: SyncQuarantine): string | null => {
  if (!workspace || !tabQuarantined(tab, workspace, workspace.group, quarantine)) {
    return null
  }
  return `Reçu d’un autre PC, non validé : ${receivedPartsOf(tab, workspace, quarantine).join(', ')}. Masqué pour Claude Code, qui demande votre accord pour agir dans cet onglet.`
}

export function SyncReceivedMark({ workspaceId, tab }: SyncReceivedMarkProps) {
  const workspace = useSessionStore((state) => state.session?.workspaces.find((candidate) => candidate.id === workspaceId))
  const quarantine = useSyncStore((state) => state.quarantine)
  const tip = receivedTipOf(tab, workspace, quarantine)
  if (!tip) {
    return null
  }
  return (
    <span className="shrink-0 text-tily-warning" data-tip={tip} aria-label={LABEL}>
      <Icon name={IconName.Remote} size={ICON_SIZE} />
    </span>
  )
}
