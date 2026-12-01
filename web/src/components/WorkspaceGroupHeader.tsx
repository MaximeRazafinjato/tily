import { memo, type KeyboardEvent, type MouseEvent, type PointerEvent } from 'react'
import type { AgentState } from '../bridge/messages'
import { groupStateCounts, nextPaneInState, type AgentMap } from '../agents/agentSummary'
import { cancelRenameGroup, commitRenameGroup, moveGroup, moveGroupBefore, newWorkspaceInGroup, openGroupNotes, startRenameGroup, toggleGroup } from '../groups/workspaceGroupActions'
import { notePreview, type Workspace, type WorkspaceGroup } from '../model/session'
import { useCommandStore } from '../store/commandStore'
import { groupCommandNotice } from '../terminal/commandNotices'
import { CommandNoticeIcon } from './CommandNoticeIcon'
import { groupRuleClass, groupRuleStyle, groupTitleClass, groupTitleStyle, workspaceCountLabel } from './groupStyles'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { InlineNameEditor } from './InlineNameEditor'
import { beginGroupDrag, groupRowId } from './workspaceDrag'
import { WorkspaceStatus } from './WorkspaceStatus'
import { COLLAPSE_KEY, EXPAND_KEY, isMenuKey, menuRequestFor, MOVE_KEYS, PANEL_DROP_LINE, PANEL_DROP_LINE_AFTER, PANEL_HOVER_BUTTON, PANEL_NOTE_BUTTON, panelFiltered, type PanelMenuRequest } from './workspacePanel'

interface WorkspaceGroupHeaderProps {
  group: WorkspaceGroup
  members: Workspace[]
  activeWorkspaceId: string
  renaming: boolean
  agents: AgentMap
  draggingSelf: boolean
  dropBefore: boolean
  dropAfter: boolean
  joinPane: (paneId: string) => void
  onOpenMenu: (request: PanelMenuRequest) => void
  filterContext: boolean
}

export const WorkspaceGroupHeader = memo(function WorkspaceGroupHeader({ group, members, activeWorkspaceId, renaming, agents, draggingSelf, dropBefore, dropAfter, joinPane, onOpenMenu, filterContext }: WorkspaceGroupHeaderProps) {
  const { id, name, collapsed, color } = group
  const firstMemberId = members[0]?.id ?? ''
  const here = collapsed && members.some((workspace) => workspace.id === activeWorkspaceId)
  const commandNotice = useCommandStore((state) => (collapsed ? groupCommandNotice(members, state.notices) : undefined))
  const preview = notePreview(group.note)
  const toggleLabel = `${collapsed ? 'Afficher' : 'Replier'} le groupe ${name} (${workspaceCountLabel(members.length)})`

  const handleToggle = () => toggleGroup(id)
  const handleNameClick = (event: MouseEvent) => {
    event.stopPropagation()
    handleToggle()
  }
  const handleRename = () => startRenameGroup(id)
  const handleOpenNotes = (event: MouseEvent) => {
    event.stopPropagation()
    openGroupNotes(id)
  }
  const handleNewWorkspace = (event: MouseEvent) => {
    event.stopPropagation()
    newWorkspaceInGroup(id)
  }
  const handleJoin = (state: AgentState) => {
    const paneId = nextPaneInState(members.flatMap((workspace) => workspace.tabs), agents, state)
    if (paneId) {
      joinPane(paneId)
    }
  }
  const handleContextMenu = (event: MouseEvent) => {
    event.preventDefault()
    onOpenMenu({ workspaceId: firstMemberId, groupId: id, x: event.clientX, y: event.clientY, returnFocus: null })
  }
  const handleKeyDown = (event: KeyboardEvent<HTMLButtonElement>) => {
    if (event.key === 'F2') {
      event.preventDefault()
      handleRename()
    } else if (isMenuKey(event)) {
      event.preventDefault()
      onOpenMenu({ ...menuRequestFor(event, firstMemberId), groupId: id })
    } else if (event.altKey && event.key in MOVE_KEYS) {
      event.preventDefault()
      moveGroup(id, MOVE_KEYS[event.key])
    } else if (!event.altKey && ((event.key === EXPAND_KEY && collapsed) || (event.key === COLLAPSE_KEY && !collapsed))) {
      event.preventDefault()
      handleToggle()
    }
  }
  const stopPropagation = (event: MouseEvent) => event.stopPropagation()
  const handlePointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (!panelFiltered()) {
      beginGroupDrag(event, id, moveGroupBefore)
    }
  }

  return (
    <div className={`relative mb-[6px] ${draggingSelf ? 'opacity-50' : ''}`} data-drop-row={groupRowId(id)}>
      {dropBefore && <span aria-hidden="true" className={PANEL_DROP_LINE} />}
      <div
        className={`group flex h-[28px] cursor-pointer items-center gap-[4px] rounded-md px-[2px] select-none ${here ? 'bg-tily-green-soft' : 'hover:bg-tily-panel'}`}
        onClick={handleToggle}
        onContextMenu={handleContextMenu}
        onPointerDown={handlePointerDown}
      >
        {renaming ? (
          <span className="flex min-w-0 flex-1 items-center gap-[4px]" onClick={stopPropagation} onContextMenu={stopPropagation}>
            <span className="w-[1px] shrink-0" />
            <InlineNameEditor value={name} label="Nom du groupe" className="h-[22px] min-w-0 flex-1 font-semibold" onCommit={commitRenameGroup} onCancel={cancelRenameGroup} />
          </span>
        ) : (
          <button
            type="button"
            data-panel-row=""
            data-row-name={name}
            aria-expanded={!collapsed}
            aria-label={toggleLabel}
            data-tip={collapsed ? `${name} · ${workspaceCountLabel(members.length)}` : name}
            className="flex h-full max-w-full min-w-0 shrink cursor-pointer items-center gap-[4px] text-left"
            onClick={handleNameClick}
            onDoubleClick={handleRename}
            onKeyDown={handleKeyDown}
          >
            <span className={`pl-[5px] ${groupTitleClass(color)} ${filterContext ? 'opacity-60' : ''}`} style={groupTitleStyle(color)}>
              {name}
            </span>
          </button>
        )}
        {preview && (
          <button type="button" className={PANEL_NOTE_BUTTON} data-tip={`${preview} · Afficher les notes`} aria-label={`Afficher les notes du groupe ${name}`} onClick={handleOpenNotes}>
            <Icon name={IconName.Note} size={11} />
          </button>
        )}
        {!renaming && <span aria-hidden="true" className={`mx-[4px] ${groupRuleClass(color)}`} style={groupRuleStyle(color)} />}
        {collapsed && commandNotice && <CommandNoticeIcon notice={commandNotice} />}
        {collapsed && <WorkspaceStatus counts={groupStateCounts(members, agents)} onJoin={handleJoin} />}
        {!preview && (
          <button type="button" className={PANEL_HOVER_BUTTON} data-tip="Ajouter une note au groupe" aria-label={`Ajouter une note au groupe ${name}`} onClick={handleOpenNotes}>
            <Icon name={IconName.NoteAdd} size={11} />
          </button>
        )}
        <button type="button" className={PANEL_HOVER_BUTTON} data-tip="Nouveau workspace dans le groupe" aria-label={`Nouveau workspace dans le groupe ${name}`} onClick={handleNewWorkspace}>
          <Icon name={IconName.Plus} size={11} />
        </button>
      </div>
      {dropAfter && <span aria-hidden="true" className={PANEL_DROP_LINE_AFTER} />}
    </div>
  )
})
