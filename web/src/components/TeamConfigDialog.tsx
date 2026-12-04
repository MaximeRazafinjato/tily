import type { ChangeEvent, KeyboardEvent } from 'react'
import type { TeamConfig } from '../task/teamConfig'
import { changeReviewerInstructions, changeTeamConfig, closeTeamConfig, saveTeamConfig, selectTeamSection, TeamSection, useTeamDialogStore } from '../team/teamConfigActions'
import { keepTabInside } from './focusTrap'
import { TeamStartupTabs } from './TeamStartupTabs'

const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const FIELD = 'w-full rounded border border-tily-line bg-tily-paper px-2.5 py-1.5 text-[12px] text-tily-ink outline-none focus:border-tily-green'
const LABEL = 'mb-1 block text-[11px] text-tily-muted'

const SECTIONS: { section: TeamSection; label: string }[] = [
  { section: TeamSection.Tasks, label: 'Tâches' },
  { section: TeamSection.Worktrees, label: 'Worktrees' },
  { section: TeamSection.Startup, label: 'Démarrage' },
  { section: TeamSection.Review, label: 'Revue' },
]

const words = (text: string): string[] => text.split(/[\s,]+/).filter(Boolean)

const setTasks = (patch: Partial<TeamConfig['tasks']>) => changeTeamConfig((config) => ({ ...config, tasks: { ...config.tasks, ...patch } }))
const setWorktrees = (patch: Partial<TeamConfig['worktrees']>) => changeTeamConfig((config) => ({ ...config, worktrees: { ...config.worktrees, ...patch } }))

const handleBranch = (event: ChangeEvent<HTMLInputElement>) => setTasks({ branch: event.target.value || null })
const handleBase = (event: ChangeEvent<HTMLInputElement>) => setTasks({ base: event.target.value || null })
const handlePlanFirst = (event: ChangeEvent<HTMLInputElement>) => setTasks({ planFirst: event.target.checked })
const handleReviewers = (event: ChangeEvent<HTMLInputElement>) => setTasks({ reviewers: words(event.target.value) })
const handleInstall = (event: ChangeEvent<HTMLInputElement>) => setWorktrees({ install: event.target.value || null })
const handleAfterCreate = (event: ChangeEvent<HTMLTextAreaElement>) => setWorktrees({ afterCreate: event.target.value.split('\n') })
const handleInstructions = (event: ChangeEvent<HTMLTextAreaElement>) => changeReviewerInstructions(event.target.value)

const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
  if (event.key === 'Escape') {
    event.preventDefault()
    closeTeamConfig()
  } else if (event.key === 'Enter' && event.ctrlKey) {
    event.preventDefault()
    saveTeamConfig()
  } else {
    keepTabInside(event)
  }
}

function TasksSection({ config }: { config: TeamConfig }) {
  return (
    <div className="flex flex-col gap-3">
      <div>
        <label className={LABEL} htmlFor="team-branch">
          Branche des tâches ({'{issue}'} et {'{titre}'})
        </label>
        <input id="team-branch" className={`${FIELD} font-mono`} value={config.tasks.branch ?? ''} placeholder="feat/{issue}-{titre}" onChange={handleBranch} />
      </div>
      <div>
        <label className={LABEL} htmlFor="team-base">
          Base
        </label>
        <input id="team-base" className={FIELD} value={config.tasks.base ?? ''} placeholder="develop" onChange={handleBase} />
      </div>
      <div>
        <label className={LABEL} htmlFor="team-reviewers" data-tip="Logins, séparés par des espaces">
          Reviewers par défaut
        </label>
        <input id="team-reviewers" className={FIELD} defaultValue={config.tasks.reviewers.join(' ')} placeholder="camille alex" onChange={handleReviewers} />
      </div>
      <label className="flex items-center gap-2 text-[12px] text-tily-ink-soft">
        <input type="checkbox" checked={config.tasks.planFirst ?? false} onChange={handlePlanFirst} />
        Plan d’abord par défaut
      </label>
      <p className="text-[11px] text-tily-muted">Modèles : .tily/modeles/*.md</p>
    </div>
  )
}

function WorktreesSection({ config }: { config: TeamConfig }) {
  return (
    <div className="flex flex-col gap-3">
      <div>
        <label className={LABEL} htmlFor="team-install" data-tip="Remplace celle détectée par Tily">
          Installation
        </label>
        <input id="team-install" className={`${FIELD} font-mono`} value={config.worktrees.install ?? ''} placeholder="pnpm install" onChange={handleInstall} />
      </div>
      <div>
        <label className={LABEL} htmlFor="team-after" data-tip="Une par ligne">
          Commandes après la création
        </label>
        <textarea id="team-after" rows={4} className={`${FIELD} resize-y font-mono`} value={config.worktrees.afterCreate.join('\n')} placeholder={'docker compose up -d db\ndotnet ef database update'} onChange={handleAfterCreate} />
      </div>
      <p className="text-[11px] text-tily-muted" data-tip="Chaque poste demande confiance avant la première exécution de ces commandes, puis à chaque changement">Confiance demandée sur chaque poste.</p>
    </div>
  )
}

function ReviewSection({ instructions }: { instructions: string }) {
  return (
    <div>
      <label className={LABEL} htmlFor="team-reviewer" data-tip=".tily/relecteur.md">
        Consignes du Claude relecteur
      </label>
      <textarea id="team-reviewer" rows={8} className={`${FIELD} resize-y`} value={instructions} placeholder="Vérifier les migrations, les messages d’erreur en français…" onChange={handleInstructions} />
    </div>
  )
}

export function TeamConfigDialog() {
  const { open, repository, section, config, instructions, error, readError, saving } = useTeamDialogStore()
  if (!open) {
    return null
  }
  return (
    <div className="absolute inset-0 z-30 flex items-start justify-center bg-tily-paper/60 pt-[8vh]">
      <div role="dialog" aria-label="Configuration d’équipe" data-team-dialog={section} className="flex max-h-[84vh] w-[620px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={handleKeyDown}>
        <div className="border-b border-tily-line px-4 py-3">
          <h2 className="text-[15px] font-semibold text-tily-ink">Configuration d’équipe</h2>
          <p className="truncate text-[11px] text-tily-muted" data-tip={repository}>
            {repository || 'Lecture du dépôt…'}
          </p>
          <div role="tablist" className="mt-2 flex gap-1">
            {SECTIONS.map((entry) => (
              <button key={entry.section} type="button" role="tab" aria-selected={section === entry.section} className={`cursor-pointer rounded px-[10px] py-[2px] text-[12px] ${section === entry.section ? 'bg-tily-green-soft text-tily-green-deep' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`} onClick={() => selectTeamSection(entry.section)}>
                {entry.label}
              </button>
            ))}
          </div>
        </div>
        <div className="min-h-[240px] overflow-y-auto px-4 py-4">
          {!config && <p className="text-[12px] text-tily-muted">Lecture de la configuration…</p>}
          {config && section === TeamSection.Tasks && <TasksSection config={config} />}
          {config && section === TeamSection.Worktrees && <WorktreesSection config={config} />}
          {config && section === TeamSection.Startup && <TeamStartupTabs tabs={config.startup.tabs} />}
          {config && section === TeamSection.Review && <ReviewSection instructions={instructions} />}
        </div>
        {readError && <p className="px-4 pb-2 text-[12px] text-tily-error" data-tip="Tily ne l’écrase pas">{readError} Corrigez le fichier à la main.</p>}
        {error && <p className="px-4 pb-2 text-[12px] text-tily-error">{error}</p>}
        <div className="flex items-center justify-end gap-2 border-t border-tily-line px-4 py-3">
          <span className="mr-auto text-[11px] text-tily-muted" data-tip="Enregistré dans le dépôt">Partagé après commit.</span>
          <button type="button" className={SECONDARY} data-tip="Échap" onClick={closeTeamConfig}>
            Annuler
          </button>
          <button type="button" className={PRIMARY} disabled={!config || !repository || saving || readError !== null} data-tip="Ctrl+Entrée" onClick={saveTeamConfig}>
            {saving ? 'Enregistrement…' : 'Enregistrer'}
          </button>
        </div>
      </div>
    </div>
  )
}
