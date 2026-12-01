import { useEffect, useMemo, useRef, useState, type KeyboardEvent } from 'react'
import { useShallow } from 'zustand/react/shallow'
import { AgentState } from '../bridge/messages'
import { TASK_GROUPS, taskEntries, taskGroup, TaskStatus, type TaskEntry } from '../model/tasks'
import { Command } from '../keyboard/commands'
import { shortcutText } from '../keyboard/shortcutLabels'
import { useAgentStore } from '../store/agentStore'
import { useSessionStore } from '../store/sessionStore'
import { useTaskStore } from '../store/taskStore'
import { closeAtelier, joinTask, reviewTask } from '../task/atelierActions'
import { openNewTask } from '../task/taskActions'
import { AgentStateIcon } from './AgentStateIcon'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { PANEL_HEADER_BUTTON } from './rightPanelStyles'

const CLOCK_MS = 30_000
const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'
const PRIMARY = 'cursor-pointer rounded border border-tily-green px-[10px] py-[3px] text-[12px] text-tily-green-deep hover:bg-tily-green-soft'

const STATUS_LABELS: Record<TaskStatus, string> = {
  [TaskStatus.Preparing]: 'Préparation',
  [TaskStatus.Working]: 'En cours',
  [TaskStatus.Waiting]: 'En attente',
  [TaskStatus.ToReview]: 'À relire',
  [TaskStatus.Failed]: 'En erreur',
  [TaskStatus.Idle]: 'Sans agent',
}

const STATUS_ICONS: Record<TaskStatus, AgentState> = {
  [TaskStatus.Preparing]: AgentState.Unknown,
  [TaskStatus.Working]: AgentState.Working,
  [TaskStatus.Waiting]: AgentState.Waiting,
  [TaskStatus.ToReview]: AgentState.Done,
  [TaskStatus.Failed]: AgentState.Error,
  [TaskStatus.Idle]: AgentState.Unknown,
}

const runPrimary = (entry: TaskEntry) => (entry.status === TaskStatus.ToReview ? reviewTask(entry.workspace.id, entry.agentPane) : joinTask(entry.workspace.id, entry.agentPane))

function TaskRow({ entry, selected }: { entry: TaskEntry; selected: boolean }) {
  const task = entry.workspace.task
  const handleJoin = () => joinTask(entry.workspace.id, entry.agentPane)
  const handleReview = () => reviewTask(entry.workspace.id, entry.agentPane)
  const summary = [entry.agent?.message, entry.agent?.detail].filter(Boolean).join(' — ')
  return (
    <div role="option" aria-selected={selected} data-task-row={entry.workspace.id} className={`flex h-[34px] items-center gap-[10px] px-[14px] text-[12px] ${selected ? 'bg-tily-green-soft' : 'hover:bg-tily-green-hover'}`}>
      <AgentStateIcon state={STATUS_ICONS[entry.status]} tip={STATUS_LABELS[entry.status]} />
      <span className="w-[86px] shrink-0 text-tily-muted">{STATUS_LABELS[entry.status]}</span>
      <span className="min-w-0 flex-1 truncate text-[13px] text-tily-ink" data-tip={task?.brief}>
        {task?.title ?? entry.workspace.name}
      </span>
      <span className="min-w-0 max-w-[30%] truncate text-tily-muted" data-tip={summary || undefined}>
        {summary}
      </span>
      <span className="max-w-[22%] shrink-0 truncate font-mono text-[11px] text-tily-ink-soft">{task?.branch}</span>
      {entry.status === TaskStatus.ToReview ? (
        <button type="button" className={ACTION} data-tip="R" onClick={handleReview}>
          Relire
        </button>
      ) : (
        <button type="button" className={ACTION} data-tip="Entrée" onClick={handleJoin}>
          Rejoindre
        </button>
      )}
    </div>
  )
}

export function AtelierView() {
  const { open, cursor, setCursor } = useTaskStore(useShallow((state) => ({ open: state.atelierOpen, cursor: state.cursor, setCursor: state.setCursor })))
  const session = useSessionStore((state) => state.session)
  const agents = useAgentStore((state) => state.agents)
  const [now, setNow] = useState(() => Date.now())
  const rootRef = useRef<HTMLElement>(null)
  const entries = useMemo(() => (session ? taskEntries(session, agents, now) : []), [session, agents, now])
  const ordered = useMemo(() => TASK_GROUPS.flatMap(({ group }) => entries.filter((entry) => taskGroup(entry.status) === group)), [entries])

  useEffect(() => {
    if (!open) {
      return
    }
    rootRef.current?.focus()
    const timer = window.setInterval(() => setNow(Date.now()), CLOCK_MS)
    return () => window.clearInterval(timer)
  }, [open])

  if (!open) {
    return null
  }

  const selected = ordered[Math.min(cursor, ordered.length - 1)]
  const waiting = entries.filter((entry) => taskGroup(entry.status) === TASK_GROUPS[0].group).length
  const newTaskKeys = shortcutText(Command.NewTask)

  const handleKeyDown = (event: KeyboardEvent<HTMLElement>) => {
    if (event.ctrlKey || event.altKey || event.metaKey || (event.target as HTMLElement).closest('input, textarea')) {
      return
    }
    if (event.key === 'Escape') {
      closeAtelier()
    } else if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      setCursor(Math.max(0, Math.min(ordered.length - 1, cursor + (event.key === 'ArrowDown' ? 1 : -1))))
    } else if (event.key === 'Enter' && selected) {
      runPrimary(selected)
    } else if ((event.key === 'r' || event.key === 'R') && selected) {
      reviewTask(selected.workspace.id, selected.agentPane)
    } else {
      return
    }
    event.preventDefault()
    event.stopPropagation()
  }

  return (
    <section ref={rootRef} tabIndex={-1} aria-label="Atelier" data-atelier="" className="absolute inset-0 z-30 flex flex-col bg-tily-panel outline-none" onKeyDown={handleKeyDown}>
      <header className="flex h-[40px] shrink-0 items-center gap-[10px] border-b border-tily-line pr-[6px] pl-[14px]">
        <span className="text-[13px] font-semibold text-tily-ink">Atelier</span>
        <span className="flex-1 text-[12px] text-tily-muted">
          {entries.length === 0 ? 'Aucune tâche' : `${entries.length} ${entries.length === 1 ? 'tâche' : 'tâches'}${waiting > 0 ? ` · ${waiting} ${waiting === 1 ? 'vous attend' : 'vous attendent'}` : ''}`}
        </span>
        <button type="button" className={PRIMARY} data-tip={newTaskKeys ? `Nouvelle tâche (${newTaskKeys})` : 'Nouvelle tâche'} onClick={openNewTask}>
          Nouvelle tâche
        </button>
        <button type="button" className={PANEL_HEADER_BUTTON} aria-label="Fermer l’Atelier" data-tip="Fermer (Échap)" onClick={closeAtelier}>
          <Icon name={IconName.Close} />
        </button>
      </header>
      <div role="listbox" aria-label="Tâches" className="min-h-0 flex-1 overflow-y-auto py-[6px]">
        {entries.length === 0 && <p className="px-[14px] py-[10px] text-[12px] text-tily-muted">Confiez un travail à Claude : une tâche crée son worktree, son workspace et lance Claude avec votre brief.</p>}
        {TASK_GROUPS.map(({ group, title, empty }) => {
          const rows = ordered.filter((entry) => taskGroup(entry.status) === group)
          if (rows.length === 0 && (!empty || entries.length === 0)) {
            return null
          }
          return (
            <div key={group} className="mb-[8px]">
              <div className="px-[14px] py-[4px] text-[11px] font-semibold text-tily-muted uppercase">
                {title} {rows.length > 0 ? rows.length : ''}
              </div>
              {rows.length === 0 ? <p className="px-[14px] text-[12px] text-tily-muted">{empty}</p> : rows.map((entry) => <TaskRow key={entry.workspace.id} entry={entry} selected={entry === selected} />)}
            </div>
          )
        })}
      </div>
    </section>
  )
}
