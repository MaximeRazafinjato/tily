import { useCallback, useRef, useState } from 'react'
import { groupStateCounts, workspaceStateCounts, type AgentMap } from '../agents/agentSummary'
import type { Workspace, WorkspaceGroup } from '../model/session'
import { useCommandStore } from '../store/commandStore'
import { groupCommandNotice, workspaceCommandNotice } from '../terminal/commandNotices'
import { ActionMenu, type ActionMenuItem } from './ActionMenu'
import { CommandNoticeIcon } from './CommandNoticeIcon'
import { groupTitleClass, groupTitleStyle, workspaceCountLabel } from './groupStyles'
import { WorkspaceStatus } from './WorkspaceStatus'

interface HeaderGroupItemProps {
  entryId: string
  group: WorkspaceGroup
  members: Workspace[]
  agents: AgentMap
  activeId: string
  shown: boolean
  onSelect: (workspaceId: string) => void
}

const placementOf = (shown: boolean): string => (shown ? 'relative' : 'invisible absolute top-0 left-0')

const stateOf = (active: boolean): string => (active ? 'bg-tily-green-soft text-tily-green-deep' : 'text-tily-ink-soft hover:bg-tily-green-hover hover:text-tily-ink')

export function HeaderGroupItem({ entryId, group, members, agents, activeId, shown, onSelect }: HeaderGroupItemProps) {
  const [open, setOpen] = useState(false)
  const buttonRef = useRef<HTMLButtonElement>(null)
  const openAtPressRef = useRef(false)
  const notices = useCommandStore((state) => state.notices)
  const commandNotice = groupCommandNotice(members, notices)
  const active = members.some((workspace) => workspace.id === activeId)
  const label = `Groupe ${group.name} · ${workspaceCountLabel(members.length)}`

  const handlePointerDown = () => {
    openAtPressRef.current = open
  }
  const handleClick = () => {
    if (!openAtPressRef.current) {
      setOpen(true)
    }
    openAtPressRef.current = false
  }
  const handleClose = useCallback(() => {
    setOpen(false)
    buttonRef.current?.focus()
  }, [])
  const items: ActionMenuItem[] = members.map((workspace) => {
    const notice = workspaceCommandNotice(workspace, notices)
    return {
      id: workspace.id,
      label: workspace.name,
      detail: (
        <span className="flex items-center gap-1.5">
          {notice && <CommandNoticeIcon notice={notice} />}
          <WorkspaceStatus counts={workspaceStateCounts(workspace, agents)} />
        </span>
      ),
      run: () => {
        setOpen(false)
        onSelect(workspace.id)
      },
    }
  })

  return (
    <span data-strip-item={entryId} className={`shrink-0 ${placementOf(shown)}`}>
      <button
        ref={buttonRef}
        type="button"
        aria-haspopup="menu"
        aria-expanded={open}
        aria-current={active || undefined}
        aria-label={label}
        data-tip={label}
        className={`flex h-[28px] w-max cursor-pointer items-center gap-[6px] rounded-md px-[8px] text-[12px] font-semibold ${stateOf(active)}`}
        onPointerDown={handlePointerDown}
        onClick={handleClick}
      >
        <span className={`max-w-[160px] ${groupTitleClass(group.color)}`} style={groupTitleStyle(group.color)}>
          {group.name}
        </span>
        {commandNotice && <CommandNoticeIcon notice={commandNotice} />}
        <WorkspaceStatus counts={groupStateCounts(members, agents)} />
      </button>
      {open && <ActionMenu label={`Workspaces du groupe ${group.name}`} items={items} onClose={handleClose} />}
    </span>
  )
}
