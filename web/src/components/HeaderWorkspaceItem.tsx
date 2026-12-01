import type { KeyboardEvent, MouseEvent } from 'react'
import type { AgentState } from '../bridge/messages'
import { nextPaneInState, type AgentMap, type StateCounts } from '../agents/agentSummary'
import type { Workspace, WorkspaceGroup } from '../model/session'
import { groupTitleClass, groupTitleStyle } from './groupStyles'
import { InlineNameEditor } from './InlineNameEditor'
import { TruncatedName } from './TruncatedName'
import { useWorkspaceHighlight } from './useWorkspaceHighlight'
import { WorkspaceStatus } from './WorkspaceStatus'
import { CommandNoticeIcon } from './CommandNoticeIcon'
import { useCommandStore } from '../store/commandStore'
import { workspaceCommandNotice } from '../terminal/commandNotices'
import type { HeaderWorkspaceActions } from './workspaceStrip'

interface HeaderWorkspaceItemProps {
  workspace: Workspace
  groupLabel?: WorkspaceGroup
  separated?: boolean
  siblings: string[]
  counts: StateCounts
  agents: AgentMap
  active: boolean
  shown: boolean
  renaming: boolean
  currentPaneId: string | undefined
  actions: HeaderWorkspaceActions
}

const placementOf = (shown: boolean): string => (shown ? '' : 'invisible absolute top-0 left-0')

const stateOf = (active: boolean): string => (active ? 'bg-tily-green-soft text-tily-green-deep' : 'text-tily-ink-soft hover:bg-tily-green-hover hover:text-tily-ink')

export function HeaderWorkspaceItem({ workspace, groupLabel, separated, siblings, counts, agents, active, shown, renaming, currentPaneId, actions }: HeaderWorkspaceItemProps) {
  const { id, name, tabs } = workspace
  const highlight = useWorkspaceHighlight(workspace)
  const commandNotice = useCommandStore((state) => workspaceCommandNotice(workspace, state.notices))

  const handleSelect = () => actions.select(id)
  const handleRename = () => actions.startRename(id)
  const handleKeyDown = (event: KeyboardEvent<HTMLButtonElement>) => {
    if (event.key === 'F2') {
      event.preventDefault()
      handleRename()
    }
  }
  const handleJoin = (state: AgentState) => {
    const paneId = nextPaneInState(tabs, agents, state, currentPaneId)
    if (paneId) {
      actions.joinPane(paneId)
    }
  }
  const stopPropagation = (event: MouseEvent) => event.stopPropagation()

  const item = (
    <div className={`flex h-[28px] w-max shrink-0 cursor-pointer items-center gap-[6px] rounded-md px-[8px] select-none ${stateOf(active)}`} onClick={handleSelect}>
      {renaming ? (
        <span className="flex" onClick={stopPropagation}>
          <InlineNameEditor value={name} label="Nom du workspace" className="h-[22px] w-[200px] text-[13px]" onCommit={actions.commitRename} onCancel={actions.cancelRename} />
        </span>
      ) : (
        <button
          type="button"
          aria-current={active || undefined}
          data-tip={name}
          className="flex h-full max-w-[200px] min-w-0 cursor-pointer items-center text-left text-[13px]"
          onDoubleClick={handleRename}
          onKeyDown={handleKeyDown}
        >
          <TruncatedName name={name} siblings={siblings} highlight={highlight} />
        </button>
      )}
      {commandNotice && <CommandNoticeIcon notice={commandNotice} />}
      <WorkspaceStatus counts={counts} onJoin={handleJoin} />
    </div>
  )

  return (
    <div data-strip-item={id} className={`flex w-max shrink-0 items-center gap-[4px] ${placementOf(shown)}`}>
      {separated && <span aria-hidden="true" className="ml-[4px] h-[18px] border-l border-tily-line" />}
      {groupLabel && (
        <span className="ml-[4px] flex h-[18px] max-w-[160px] shrink-0 items-center border-l border-tily-line pl-[8px]">
          <span className={groupTitleClass(groupLabel.color)} style={groupTitleStyle(groupLabel.color)}>
            {groupLabel.name}
          </span>
        </span>
      )}
      {item}
    </div>
  )
}
