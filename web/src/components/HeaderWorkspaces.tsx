import { useRef } from 'react'
import { workspaceStateCounts } from '../agents/agentSummary'
import { activeTab, type Workspace, type WorkspaceGroup } from '../model/session'
import { workspaceBlocks } from '../model/workspaceGroups'
import { useAgentStore } from '../store/agentStore'
import { HeaderGroupItem } from './HeaderGroupItem'
import { HeaderWorkspaceItem } from './HeaderWorkspaceItem'
import { useStripWidths } from './useStripWidths'
import { WorkspaceOverflow } from './WorkspaceOverflow'
import { stripEntries, visibleIndexes, type HeaderWorkspaceActions } from './workspaceStrip'

interface HeaderWorkspacesProps {
  workspaces: Workspace[]
  groups: WorkspaceGroup[]
  activeId: string
  renamingId: string | null
  actions: HeaderWorkspaceActions
}

const ID_SEPARATOR = '\n'

export function HeaderWorkspaces({ workspaces, groups, activeId, renamingId, actions }: HeaderWorkspacesProps) {
  const agents = useAgentStore((state) => state.agents)
  const stripRef = useRef<HTMLElement>(null)
  const entries = stripEntries(workspaceBlocks({ workspaces, groups }))
  const { space, overflow, items } = useStripWidths(stripRef, entries.map((entry) => `${entry.id}:${entry.label?.id ?? ''}:${entry.separated ? 1 : 0}`).join(ID_SEPARATOR))
  const entryHolding = (workspaceId: string | null) => entries.findIndex((entry) => entry.members.some((workspace) => workspace.id === workspaceId))
  const activeIndex = Math.max(0, entryHolding(activeId))
  const renamingIndex = entryHolding(renamingId)
  const pinnedIndex = renamingIndex >= 0 ? renamingIndex : activeIndex
  const shown = new Set(visibleIndexes(entries.map((entry) => items[entry.id] ?? 0), pinnedIndex, space, overflow))
  const hidden = entries.filter((_, index) => !shown.has(index)).flatMap((entry) => entry.members)
  const names = workspaces.map((workspace) => workspace.name)
  const activeWorkspace = workspaces.find((workspace) => workspace.id === activeId) ?? workspaces[0]
  const currentPaneId = activeWorkspace ? activeTab(activeWorkspace).active : undefined

  return (
    <nav ref={stripRef} aria-label="Workspaces" className="relative flex h-full min-w-0 flex-1 items-center gap-[4px]">
      <div className="relative flex h-full min-w-0 items-center gap-[4px] overflow-hidden">
        {entries.map(({ id, workspace, group, label, separated, members }, index) => {
          if (workspace) {
            const active = workspace.id === activeWorkspace?.id
            return (
              <HeaderWorkspaceItem
                key={id}
                workspace={workspace}
                groupLabel={label}
                separated={separated}
                siblings={names}
                counts={workspaceStateCounts(workspace, agents)}
                agents={agents}
                active={active}
                shown={shown.has(index)}
                renaming={workspace.id === renamingId}
                currentPaneId={active ? currentPaneId : undefined}
                actions={actions}
              />
            )
          }
          return group ? <HeaderGroupItem key={id} entryId={id} group={group} members={members} agents={agents} activeId={activeWorkspace?.id ?? ''} shown={shown.has(index)} onSelect={actions.select} /> : null
        })}
      </div>
      <WorkspaceOverflow workspaces={hidden} agents={agents} onSelect={actions.select} />
    </nav>
  )
}
