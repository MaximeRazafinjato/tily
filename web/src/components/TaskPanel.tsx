import { useEffect, useMemo, useState } from 'react'
import { MergeRequestState } from '../bridge/forgeMessages'
import { openChatInTerminal, resumeChat } from '../chat/chatActions'
import { openSendToClaude } from '../claude/claudeSendActions'
import { requestBranchMergeRequests } from '../forge/mergeRequestActions'
import { kindNoun } from '../forge/mergeRequestLabels'
import { activePane, activeTab, activeWorkspace, type Workspace } from '../model/session'
import { TASK_STATUS_ICONS, TASK_STATUS_LABELS, taskEntry, TaskStatus } from '../model/tasks'
import { useAgentStore } from '../store/agentStore'
import { taskBranchKey, useForgeStore } from '../store/forgeStore'
import { useSessionStore } from '../store/sessionStore'
import { cleanTask, joinTask, openTaskMergeRequest, reviewTask, toggleAtelier } from '../task/atelierActions'
import { adoptWorkspaceAsTask, openTaskMergeRequestForm } from '../task/taskActions'
import { AgentStateIcon } from './AgentStateIcon'
import { ChatConversation } from './ChatConversation'
import { MergeRequestPill } from './MergeRequestPill'
import { TaskCaptures } from './TaskCaptures'
import { TaskChecks } from './TaskChecks'
import { TaskDiscussions } from './TaskDiscussions'
import { TaskGreenLight } from './TaskGreenLight'
import { TaskReportCard } from './TaskReportCard'
import { TaskSteps } from './TaskSteps'
import { TaskTurns } from './TaskTurns'

const ACTION = 'cursor-pointer rounded border border-tily-line px-[8px] py-[3px] text-left text-[12px] text-tily-ink hover:bg-tily-green-hover'
const PRIMARY = 'cursor-pointer rounded border border-tily-green px-[8px] py-[3px] text-left text-[12px] text-tily-green-deep hover:bg-tily-green-soft'
const SECTION = 'text-[11px] font-semibold text-tily-muted uppercase'
const CLOCK_MS = 30_000

function NotATask({ workspace }: { workspace: Workspace }) {
  const handleAdopt = () => adoptWorkspaceAsTask(workspace.id)
  return (
    <div data-task-panel="" tabIndex={-1} className="flex flex-col gap-3 px-3 py-2 text-[12px] text-tily-muted outline-none">
      <p>Ce workspace n’est pas une tâche. Une tâche suit une branche et son Claude jusqu’à la MR, et apparaît dans l’Atelier.</p>
      <button type="button" className={PRIMARY} data-tip="Titre : nom du workspace ; branche : celle du pane actif" onClick={handleAdopt}>
        Faire de ce workspace une tâche
      </button>
      <button type="button" className={ACTION} onClick={toggleAtelier}>
        Ouvrir l’Atelier
      </button>
    </div>
  )
}

export function TaskPanel() {
  const session = useSessionStore((state) => state.session)
  const agents = useAgentStore((state) => state.agents)
  const workspace = session ? activeWorkspace(session) : undefined
  const task = workspace?.task
  const path = task?.worktree ?? (workspace ? activePane(activeTab(workspace)).path : '')
  const forge = useForgeStore((state) => (task ? state.branches[taskBranchKey(path, task.branch)] : undefined))
  const [now, setNow] = useState(() => Date.now())
  const entry = useMemo(() => (workspace ? taskEntry(workspace, agents, now, forge) : null), [workspace, agents, now, forge])

  useEffect(() => {
    const timer = window.setInterval(() => setNow(Date.now()), CLOCK_MS)
    return () => window.clearInterval(timer)
  }, [])

  useEffect(() => {
    if (task && path) {
      requestBranchMergeRequests(path, task.branch, false, true)
    }
  }, [path, task])

  if (!workspace || !entry) {
    return null
  }
  if (!task) {
    return <NotATask workspace={workspace} />
  }

  const handleJoin = () => joinTask(workspace.id, entry.agentPane)
  const handleReview = () => reviewTask(workspace.id, entry.agentPane)
  const handleMessage = () => openSendToClaude(entry.agentPane ?? activeTab(workspace).active)
  const handleMergeRequest = () => void openTaskMergeRequestForm(path, task)
  const handleOpenMergeRequest = () => entry.mergeRequest && openTaskMergeRequest(entry.mergeRequest.url)
  const handleClean = () => cleanTask(workspace.id)
  const handleResumeChat = () => task.chatPane && resumeChat(task.chatPane, task)
  const handleChatTerminal = () => task.chatPane && openChatInTerminal(task.chatPane, task)
  const summary = [entry.agent?.message, entry.agent?.detail].filter(Boolean).join(' — ')
  const noun = kindNoun(forge?.forge?.kind)

  return (
    <div data-task-panel="" tabIndex={-1} className="flex min-h-0 flex-1 flex-col gap-3 overflow-y-auto px-3 pb-3 outline-none">
      <div>
        <h3 className="text-[14px] font-semibold text-tily-ink">{task.title}</h3>
        <div className="mt-1 flex items-center gap-[6px] text-[12px] text-tily-ink-soft">
          <AgentStateIcon state={TASK_STATUS_ICONS[entry.status]} tip={TASK_STATUS_LABELS[entry.status]} />
          <span>{TASK_STATUS_LABELS[entry.status]}</span>
          {task.planFirst && <span className="text-tily-muted">· plan d’abord</span>}
        </div>
        <div className="mt-1 flex min-w-0 items-center gap-[6px]">
          <span className="min-w-0 truncate font-mono text-[11px] text-tily-ink-soft" data-tip={path}>
            {task.branch}
          </span>
          <MergeRequestPill path={path} branch={task.branch} />
        </div>
      </div>
      {entry.mergeRequest && entry.mergeRequest.state === MergeRequestState.Merged && <TaskReportCard path={path} task={task} mergeRequest={entry.mergeRequest} />}
      <TaskGreenLight path={path} branch={task.branch} workspaceId={workspace.id} agentPane={entry.agentPane} mergeRequest={entry.mergeRequest} steps={task.steps ?? []} />
      <TaskSteps workspaceId={workspace.id} steps={task.steps ?? []} />
      {task.chatPane && <ChatConversation pane={task.chatPane} savedSession={task.conversation} onResume={handleResumeChat} onTerminal={handleChatTerminal} />}
      {summary && (
        <div>
          <div className={SECTION}>Claude</div>
          <p className="mt-1 text-[12px] whitespace-pre-wrap text-tily-ink">{summary}</p>
        </div>
      )}
      {entry.mergeRequest && entry.mergeRequest.state === MergeRequestState.Open && <TaskChecks key={`${path}#${entry.mergeRequest.number}`} path={path} mergeRequest={entry.mergeRequest} claudePane={entry.agentPane ?? activeTab(workspace).active} />}
      {entry.mergeRequest && entry.mergeRequest.state === MergeRequestState.Open && <TaskDiscussions key={`${path}#${entry.mergeRequest.number}`} path={path} mergeRequest={entry.mergeRequest} claudePane={entry.agentPane ?? activeTab(workspace).active} />}
      <div className="flex flex-col gap-[6px]">
        <button type="button" className={entry.agentPane ? PRIMARY : ACTION} onClick={handleJoin}>
          Rejoindre {entry.agentPane ? 'Claude' : 'le workspace'}
        </button>
        <button type="button" className={ACTION} data-tip="Revue de la branche contre sa base" onClick={handleReview}>
          Relire la branche
        </button>
        <button type="button" className={ACTION} onClick={handleMessage}>
          Message à Claude…
        </button>
        {entry.status === TaskStatus.Merged && (
          <button type="button" className={PRIMARY} data-tip="Supprime le worktree, la branche et la base, et ferme ses panes, après confirmation" onClick={handleClean}>
            Nettoyer…
          </button>
        )}
        {entry.mergeRequest && (
          <button type="button" className={ACTION} onClick={handleOpenMergeRequest}>
            Ouvrir {entry.mergeRequest.reference}
          </button>
        )}
        {forge?.creatable && (
          <button type="button" className={ACTION} onClick={handleMergeRequest}>
            Créer la {noun}
          </button>
        )}
      </div>
      <TaskTurns path={path} agentPane={entry.agentPane ?? null} />
      <TaskCaptures workspaceId={workspace.id} claudePane={entry.agentPane ?? activeTab(workspace).active} captures={task.captures ?? []} />
      <div>
        <div className={SECTION}>Brief</div>
        <p className="mt-1 text-[12px] whitespace-pre-wrap text-tily-ink">{task.brief || 'Aucun brief.'}</p>
      </div>
      <p className="text-[11px] text-tily-muted">Créée le {new Date(task.createdAtUtc).toLocaleString('fr-FR', { dateStyle: 'short', timeStyle: 'short' })}</p>
    </div>
  )
}
