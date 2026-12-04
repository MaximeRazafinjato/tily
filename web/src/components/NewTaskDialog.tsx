import { useEffect, useRef, type ChangeEvent, type KeyboardEvent, type PointerEvent } from 'react'
import { useShallow } from 'zustand/react/shallow'
import { useAgentStore } from '../store/agentStore'
import { useSessionStore } from '../store/sessionStore'
import { MissionAutonomy } from '../model/session'
import { TaskSource, useTaskStore, type TaskDraft } from '../store/taskStore'
import { BypassPromptChoice } from './BypassPromptChoice'
import { changeTaskDraft, closeNewTask, queueNewTask, startTask, trustTeamCommands } from '../task/taskActions'
import { agentLimit, agentsAtWork } from '../task/taskQueue'
import { keepTabInside } from './focusTrap'
import { TaskIssuePicker } from './TaskIssuePicker'
import { TaskTemplatePicker } from './TaskTemplatePicker'

const TITLE = 'Nouvelle tâche'
const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const FIELD = 'w-full rounded border border-tily-line bg-tily-paper px-2.5 py-1.5 text-[13px] text-tily-ink outline-none focus:border-tily-green'
const LABEL = 'mb-1 block text-[11px] text-tily-muted'

const handleTitle = (event: ChangeEvent<HTMLInputElement>) => changeTaskDraft({ title: event.target.value })
const handleBrief = (event: ChangeEvent<HTMLTextAreaElement>) => changeTaskDraft({ brief: event.target.value })
const handleBranch = (event: ChangeEvent<HTMLInputElement>) => changeTaskDraft({ branch: event.target.value })
const handleBase = (event: ChangeEvent<HTMLInputElement>) => changeTaskDraft({ base: event.target.value })
const handlePlanFirst = (event: ChangeEvent<HTMLInputElement>) => changeTaskDraft({ planFirst: event.target.checked })
const handleInstall = (event: ChangeEvent<HTMLInputElement>) => changeTaskDraft({ install: event.target.checked })
const handleDatabase = (event: ChangeEvent<HTMLInputElement>) => changeTaskDraft({ database: event.target.checked })
const handleStart = () => void startTask()
const handleQueue = () => void queueNewTask()
const handleDeclineTeam = () => changeTaskDraft({ teamDeclined: true })
const handleTrustTeam = () => void trustTeamCommands()
const handleSkipBypass = (event: ChangeEvent<HTMLInputElement>) => changeTaskDraft({ skipBypassPrompt: event.target.checked })
const AUTONOMIES: { autonomy: MissionAutonomy; label: string; tip: string }[] = [
  { autonomy: MissionAutonomy.All, label: 'Tout, commandes comprises', tip: 'Claude agit sans demander dans le worktree de la tâche (--permission-mode bypassPermissions)' },
  { autonomy: MissionAutonomy.Edits, label: 'Modifications sans demander', tip: 'Les commandes restent sur demande (--permission-mode acceptEdits)' },
  { autonomy: MissionAutonomy.Ask, label: 'Tout sur demande', tip: 'Chaque action demande votre accord dans le terminal de Claude' },
]
const handleUnlinkIssue = () => changeTaskDraft({ issue: null })
const SOURCES: { source: TaskSource; label: string }[] = [
  { source: TaskSource.Text, label: 'Texte' },
  { source: TaskSource.Issue, label: 'Issue' },
  { source: TaskSource.Template, label: 'Modèle' },
]
const MODE = 'cursor-pointer rounded px-[10px] py-[2px] text-[12px]'

const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
  if (event.target === event.currentTarget) {
    closeNewTask()
  }
}

const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
  if (event.key === 'Escape') {
    event.preventDefault()
    closeNewTask()
  } else if (event.key === 'Enter' && event.ctrlKey && event.shiftKey) {
    event.preventDefault()
    void queueNewTask()
  } else if (event.key === 'Enter' && event.ctrlKey) {
    event.preventDefault()
    void startTask()
  } else {
    keepTabInside(event)
  }
}

function Check({ label, tip, checked, onChange }: { label: string; tip: string; checked: boolean; onChange: (event: ChangeEvent<HTMLInputElement>) => void }) {
  return (
    <label className="flex cursor-pointer items-center gap-[6px] text-[12px] text-tily-ink-soft" data-tip={tip}>
      <input type="checkbox" checked={checked} className="accent-[var(--color-tily-green)]" onChange={onChange} />
      {label}
    </label>
  )
}

function NewTaskContent({ draft }: { draft: TaskDraft }) {
  const { error, starting } = useTaskStore(useShallow((state) => ({ error: state.error, starting: state.starting })))
  const titleRef = useRef<HTMLInputElement>(null)
  const session = useSessionStore((state) => state.session)
  const agents = useAgentStore((state) => state.agents)
  const atWork = agentsAtWork(session, agents)
  const limit = agentLimit()
  const full = atWork >= limit

  useEffect(() => {
    titleRef.current?.focus()
  }, [])

  return (
    <div className="absolute inset-0 z-40 flex items-start justify-center bg-tily-paper/60 pt-[8vh]" onPointerDown={handleBackdropPointerDown}>
      <div role="dialog" aria-label={TITLE} className="flex max-h-[84vh] w-[620px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={handleKeyDown}>
        <div className="border-b border-tily-line px-4 py-3">
          <div className="flex items-center gap-3">
            <h2 className="text-[15px] font-semibold text-tily-ink">{TITLE}</h2>
            <span role="group" aria-label="Source de la tâche" className="flex items-center gap-[2px] rounded-md border border-tily-line p-[2px]">
              {SOURCES.map((entry) => (
                <button key={entry.source} type="button" aria-pressed={draft.source === entry.source} className={`${MODE} ${draft.source === entry.source ? 'bg-tily-green-soft text-tily-green-deep' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`} onClick={() => changeTaskDraft({ source: entry.source })}>
                  {entry.label}
                </button>
              ))}
            </span>
          </div>
        </div>
        <div className="flex min-h-0 flex-1 flex-col gap-3 overflow-y-auto px-4 py-4">
          {draft.source === TaskSource.Issue && <TaskIssuePicker repository={draft.repository} chosen={draft.issue} />}
          {draft.source === TaskSource.Template && <TaskTemplatePicker repository={draft.repository} chosen={draft.template} />}
          <div>
            <label className={LABEL} htmlFor="task-title">
              Titre
            </label>
            <input id="task-title" ref={titleRef} className={FIELD} value={draft.title} placeholder="Pagination de la liste des dossiers" onChange={handleTitle} />
          </div>
          <div>
            <label className={LABEL} htmlFor="task-brief">
              Brief — premier message de Claude
            </label>
            <textarea id="task-brief" rows={6} className={`${FIELD} resize-y`} value={draft.brief} placeholder="Ce qu’il faut faire, ce qui est attendu, les contraintes." onChange={handleBrief} />
            {draft.issue !== null && draft.source !== TaskSource.Issue && (
              <p data-task-issue-link="" className="mt-1 flex items-center gap-2 text-[11px] text-tily-muted">
                Liée à l’issue #{draft.issue} : sa MR la fermera.
                <button type="button" className="cursor-pointer text-tily-ink-soft underline hover:text-tily-ink" onClick={handleUnlinkIssue}>
                  Délier
                </button>
              </p>
            )}
          </div>
          <div>
            <span className={LABEL}>Dépôt</span>
            <span className="block truncate text-[12px] text-tily-ink-soft" data-tip={draft.repository || undefined}>
              {draft.repository || 'Lecture du dépôt du pane actif…'}
            </span>
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className={LABEL} htmlFor="task-base">
                Base
              </label>
              <input id="task-base" className={FIELD} value={draft.base} placeholder="Base des worktrees" onChange={handleBase} />
            </div>
            <div>
              <label className={LABEL} htmlFor="task-branch">
                Branche
              </label>
              <input id="task-branch" className={`${FIELD} font-mono text-[12px]`} value={draft.branch} placeholder="feat/…" onChange={handleBranch} />
            </div>
          </div>
          <div className="flex flex-wrap gap-4">
            <Check label="Plan d’abord" tip="Claude propose un plan à valider avant de modifier quoi que ce soit" checked={draft.planFirst} onChange={handlePlanFirst} />
            <Check label="pnpm install" tip="Installer les dépendances dans un pane sous Claude" checked={draft.install} onChange={handleInstall} />
            <Check label="Base répliquée" tip="Répliquer la base de données du dépôt pour le worktree" checked={draft.database} onChange={handleDatabase} />
          </div>
          <div>
            <span className={LABEL}>Autonomie de Claude</span>
            <div role="radiogroup" aria-label="Autonomie de Claude" className="flex flex-wrap gap-2">
              {AUTONOMIES.map((entry) => (
                <button key={entry.autonomy} type="button" role="radio" aria-checked={draft.autonomy === entry.autonomy} data-tip={entry.tip} className={`${MODE} border ${draft.autonomy === entry.autonomy ? 'border-tily-green bg-tily-green-soft text-tily-green-deep' : 'border-tily-line text-tily-ink-soft hover:bg-tily-green-hover'}`} onClick={() => changeTaskDraft({ autonomy: entry.autonomy })}>
                  {entry.label}
                </button>
              ))}
            </div>
            {draft.planFirst && <p className="mt-1 text-[11px] text-tily-muted">Plan d’abord : Claude démarre en mode plan, l’autonomie se choisit à la validation du plan.</p>}
          </div>
          {draft.autonomy === MissionAutonomy.All && !draft.planFirst && <BypassPromptChoice checked={draft.skipBypassPrompt ?? false} onChange={handleSkipBypass} />}
          {draft.team && draft.team.commands.length > 0 && !draft.team.trusted && !draft.teamDeclined && (
            <div data-team-trust="" className="rounded border border-tily-warning/60 bg-tily-paper px-3 py-2 text-[12px] text-tily-ink-soft">
              <p>Ce projet partage des commandes, lancées dans le worktree à la création d’une tâche :</p>
              <ul className="my-1 font-mono text-[11px] text-tily-ink">
                {draft.team.commands.map((command) => (
                  <li key={command}>{command}</li>
                ))}
              </ul>
              <div className="flex items-center gap-2">
                <span className="flex-1 text-[11px] text-tily-muted">Redemandé si ces commandes changent.</span>
                <button type="button" className={SECONDARY} onClick={handleDeclineTeam}>
                  Pas maintenant
                </button>
                <button type="button" className={PRIMARY} onClick={handleTrustTeam}>
                  Faire confiance
                </button>
              </div>
            </div>
          )}
          {draft.team?.exists && !draft.team.error && (
            <p data-team-config="" className="text-[11px] text-tily-muted" data-tip={draft.team.file}>
              Configuration d’équipe du dépôt appliquée (.tily/equipe.json){draft.team.config.tasks.branch ? ` · branches ${draft.team.config.tasks.branch}` : ''}.
            </p>
          )}
          {error && <p className="text-[12px] text-tily-error">{error}</p>}
        </div>
        <div className="flex items-center justify-end gap-2 border-t border-tily-line px-4 py-3">
          <span data-agents-at-work="" className={`mr-auto text-[12px] ${full ? 'text-tily-warning' : 'text-tily-muted'}`} data-tip="Tâches dont le Claude travaille ou attend une réponse (réglage : Agents au travail en même temps)">
            Agents au travail : {atWork}/{limit}
            {full ? ' · la tâche partira dans la file' : ''}
          </span>
          <button type="button" className={SECONDARY} data-tip="Échap" onClick={closeNewTask}>
            Annuler
          </button>
          <button type="button" className={SECONDARY} data-tip="Ctrl+Maj+Entrée : démarre dès qu’un agent finit son tour" disabled={starting || !draft.repository} onClick={handleQueue}>
            Ajouter à la file
          </button>
          <button type="button" className={PRIMARY} data-tip={full ? 'Ctrl+Entrée : limite atteinte, la tâche part dans la file' : 'Ctrl+Entrée'} disabled={starting || !draft.repository} onClick={handleStart}>
            {starting ? 'Préparation…' : 'Démarrer'}
          </button>
        </div>
      </div>
    </div>
  )
}

export function NewTaskDialog() {
  const draft = useTaskStore((state) => state.draft)
  return draft ? <NewTaskContent draft={draft} /> : null
}
