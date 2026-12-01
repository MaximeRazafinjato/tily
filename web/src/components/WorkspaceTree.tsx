import { useCallback, useMemo, useState, type MouseEvent } from 'react'
import { useShallow } from 'zustand/react/shallow'
import { openCloneDialog } from '../clone/cloneActions'
import type { Session } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { useHostStore } from '../store/hostStore'
import { WorktreePickerKind } from '../store/worktreeStore'
import { openWorktreePicker } from '../worktree/worktreeActions'
import { worktreesOfTabs } from '../worktree/worktreePaths'
import { useUiStore } from '../store/uiStore'
import { ActivityPanel } from './ActivityPanel'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { WorkspaceContextMenu } from './WorkspaceContextMenu'
import { WorkspaceItem } from './WorkspaceItem'
import { dropLineAt, dropsAtEnd, groupRowId } from './workspaceDrag'
import { WorkspaceGroupHeader } from './WorkspaceGroupHeader'
import { workspaceBlocks } from '../model/workspaceGroups'
import { workspaceTreeUnfolded } from '../model/workspaceTree'
import { sortWorkspaceTree, toggleWorkspaceTreeFolding } from '../groups/workspaceTreeActions'
import { useAltHeld } from './useAltHeld'
import type { Workspace } from '../model/session'
import { handlePanelRowKeys, menuPlaceOf, PANEL_DROP_LINE, type PanelMenuRequest, type WorkspacePanelActions } from './workspacePanel'
import { Command } from '../keyboard/commands'
import { useShortcutTip } from '../keyboard/shortcutLabels'
import type { GitContext } from '../bridge/messages'
import { filterWorkspaceTree, isFilterActive } from '../model/workspaceFilter'
import { openWorkspaceFilter } from '../groups/workspaceFilterActions'
import { WorkspaceFilterField } from './WorkspaceFilterField'

interface WorkspaceTreeProps {
  session: Session
  renamingWorkspaceId: string | null
  renamingTabId: string | null
  actions: WorkspacePanelActions
}

const NAME_SEPARATOR = '\n'
const GROUP_RAIL = 'pointer-events-none absolute top-[34px] -bottom-[3px] -left-[6px] w-[2px] rounded-full'
const HEADER_BUTTON = 'flex size-[24px] cursor-pointer items-center justify-center rounded-md text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink'

const handleCreateWorktree = (): void => openWorktreePicker(WorktreePickerKind.Source)
const handleCloneRepository = (): void => openCloneDialog()
const handleKeepFocus = (event: MouseEvent): void => event.preventDefault()
const NO_CONTEXTS: Record<string, GitContext> = {}

export function WorkspaceTree({ session, renamingWorkspaceId, renamingTabId, actions }: WorkspaceTreeProps) {
  const { draggingTabId, tabDropTarget, springWorkspaceIds, draggingWorkspaceId, draggingGroupId, workspaceDropTarget, renamingGroupId } = useUiStore(
    useShallow((state) => ({
      draggingTabId: state.draggingTabId,
      tabDropTarget: state.tabDropTarget,
      springWorkspaceIds: state.springWorkspaceIds,
      draggingWorkspaceId: state.draggingWorkspaceId,
      draggingGroupId: state.draggingGroupId,
      workspaceDropTarget: state.workspaceDropTarget,
      renamingGroupId: state.renamingGroupId,
    })),
  )
  const filterText = useUiStore((state) => state.workspaceFilter)
  const filtering = isFilterActive(filterText)
  const contexts = useHostStore((state) => (filtering ? state.contexts : NO_CONTEXTS))
  const filter = useMemo(() => (isFilterActive(filterText) ? filterWorkspaceTree(session, filterText, contexts) : null), [session, filterText, contexts])
  const dragging = draggingWorkspaceId !== null || draggingGroupId !== null
  const dropTargetShown = dragging ? workspaceDropTarget : null
  const agents = useAgentStore((state) => state.agents)
  const openProjectTip = useShortcutTip('Ouvrir un projet', Command.Projects)
  const cloneRepositoryTip = useShortcutTip('Cloner un dépôt', Command.CloneRepository)
  const createWorktreeTip = useShortcutTip('Créer un worktree', Command.CreateWorktree)
  const newWorkspaceTip = useShortcutTip('Nouveau workspace', Command.NewWorkspace)
  const sortTip = useShortcutTip('Trier groupes, workspaces et onglets par ordre alphabétique', Command.SortWorkspaces)
  const altHeld = useAltHeld()
  const treeUnfolded = altHeld && workspaceTreeUnfolded(session)
  const foldingLabel = treeUnfolded ? 'Tout replier' : 'Tout déplier'
  const foldingTip = useShortcutTip(foldingLabel, Command.ToggleWorkspaceFolding)
  const [menu, setMenu] = useState<PanelMenuRequest | null>(null)
  const namesKey = session.workspaces.map((workspace) => workspace.name).join(NAME_SEPARATOR)
  const workspaceNames = useMemo(() => namesKey.split(NAME_SEPARATOR), [namesKey])

  const handleOpenMenu = useCallback((request: PanelMenuRequest) => setMenu(request), [])
  const handleRunMenu = useCallback(() => setMenu(null), [])
  const handleDismissMenu = useCallback(() => {
    const returnFocus = menu?.returnFocus
    setMenu(null)
    if (returnFocus?.isConnected) {
      returnFocus.focus()
    }
  }, [menu])

  return (
    <aside data-surface="paper" className="@container flex h-full min-h-0 flex-col bg-tily-paper" style={{ width: session.sidebar }}>
      <div className="flex h-[36px] shrink-0 items-center gap-[2px] pr-[6px] pl-[12px] text-[11px] font-semibold tracking-[0.06em] text-tily-muted uppercase">
        <span className="flex-1">Workspaces</span>
        {altHeld ? (
          <>
            <button type="button" className={HEADER_BUTTON} aria-label="Trier par ordre alphabétique" data-tip={sortTip} onMouseDown={handleKeepFocus} onClick={sortWorkspaceTree}>
              <Icon name={IconName.Sort} />
            </button>
            <button type="button" className={HEADER_BUTTON} aria-label={foldingLabel} data-tip={foldingTip} onMouseDown={handleKeepFocus} onClick={toggleWorkspaceTreeFolding}>
              <Icon name={treeUnfolded ? IconName.CollapseAll : IconName.ExpandAll} />
            </button>
          </>
        ) : (
          <>
            <button type="button" className={HEADER_BUTTON} aria-label="Ouvrir un projet" data-tip={openProjectTip} onClick={actions.openProjects}>
              <Icon name={IconName.Project} />
            </button>
            <button type="button" className={HEADER_BUTTON} aria-label="Cloner un dépôt" data-tip={cloneRepositoryTip} onClick={handleCloneRepository}>
              <Icon name={IconName.Clone} />
            </button>
            <button type="button" className={HEADER_BUTTON} aria-label="Créer un worktree" data-tip={createWorktreeTip} onClick={handleCreateWorktree}>
              <Icon name={IconName.Worktree} />
            </button>
            <button type="button" className={HEADER_BUTTON} aria-label="Nouveau workspace" data-tip={newWorkspaceTip} onClick={actions.newWorkspace}>
              <Icon name={IconName.Plus} />
            </button>
            <button type="button" className={HEADER_BUTTON} aria-label="Filtrer groupes, workspaces et onglets" data-tip="Filtrer groupes, workspaces et onglets" onClick={openWorkspaceFilter}>
              <Icon name={IconName.Search} />
            </button>
          </>
        )}
      </div>
      {filterText !== null && <WorkspaceFilterField text={filterText} activeWorkspaceId={session.active} />}
      <nav className="min-h-0 flex-1 overflow-auto px-[8px] pb-[8px]" data-workspace-list="" data-perch-viewport="" data-basket="" onKeyDown={handlePanelRowKeys}>
        {filter && filter.shownWorkspaces.size === 0 && <p className="px-[6px] py-[4px] text-[12px] text-tily-muted">Aucun résultat.</p>}
        {workspaceBlocks(session).map(({ group, workspaces: blockWorkspaces }) => {
          const workspaces = filter ? blockWorkspaces.filter((workspace) => filter.shownWorkspaces.has(workspace.id)) : blockWorkspaces
          if (workspaces.length === 0) {
            return null
          }
          const renderWorkspace = (workspace: Workspace) => (
            <WorkspaceItem
              key={workspace.id}
              workspace={workspace}
              workspaceNames={workspaceNames}
              selected={workspace.id === session.active}
              renaming={workspace.id === renamingWorkspaceId}
              renamingTabId={workspace.tabs.some((tab) => tab.id === renamingTabId) ? renamingTabId : null}
              springOpen={springWorkspaceIds.includes(workspace.id)}
              agents={agents}
              draggingTabId={workspace.tabs.some((tab) => tab.id === draggingTabId) ? draggingTabId : null}
              dropTarget={tabDropTarget?.workspaceId === workspace.id ? tabDropTarget : null}
              draggingSelf={workspace.id === draggingWorkspaceId || (group !== undefined && group.id === draggingGroupId)}
              dropBefore={dropLineAt(dropTargetShown, workspace.id, false)}
              dropAfter={dropLineAt(dropTargetShown, workspace.id, true)}
              actions={actions}
              onOpenMenu={handleOpenMenu}
              shownTabIds={filter?.shownTabs ?? null}
              filterContext={filter?.context.has(workspace.id) ?? false}
            />
          )
          if (!group) {
            return workspaces.map(renderWorkspace)
          }
          const shownGroup = filter && group.collapsed ? { ...group, collapsed: false } : group
          return (
            <div key={group.id} className="relative" data-group-slot={group.id}>
              <WorkspaceGroupHeader
                group={shownGroup}
                filterContext={filter?.context.has(group.id) ?? false}
                members={blockWorkspaces}
                activeWorkspaceId={session.active}
                renaming={group.id === renamingGroupId}
                agents={agents}
                draggingSelf={group.id === draggingGroupId}
                dropBefore={dropLineAt(dropTargetShown, groupRowId(group.id), false)}
                dropAfter={dropLineAt(dropTargetShown, groupRowId(group.id), true)}
                joinPane={actions.joinPane}
                onOpenMenu={handleOpenMenu}
              />
              {!shownGroup.collapsed && (
                <>
                  <span aria-hidden="true" className={`${GROUP_RAIL} ${group.color ? '' : 'bg-tily-line'}`} style={group.color ? { backgroundColor: group.color } : undefined} />
                  {workspaces.map(renderWorkspace)}
                </>
              )}
            </div>
          )
        })}
        {dropsAtEnd(dropTargetShown) && (
          <div aria-hidden="true" className="relative h-[4px]">
            <span className={PANEL_DROP_LINE} />
          </div>
        )}
      </nav>
      <ActivityPanel session={session} />
      {menu && (
        <WorkspaceContextMenu
          request={menu}
          place={menuPlaceOf(session, menu)}
          actions={actions}
          worktrees={menu.groupId ? [] : worktreesOfTabs(session, menu.workspaceId, menu.tabId, useHostStore.getState().contexts)}
          onRun={handleRunMenu}
          onDismiss={handleDismissMenu}
        />
      )}
    </aside>
  )
}
