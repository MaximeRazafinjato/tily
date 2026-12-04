import type { ChangeEvent, KeyboardEvent } from 'react'
import { Command } from '../keyboard/commands'
import { useLeaderText, useShortcutText } from '../keyboard/shortcutLabels'
import { activateMcpServer, changeWizardRoot, finishOnboardingWizard, installAgentHooks, moveWizard, refreshWizardTools, saveWizardRoot, signInForge, useWizardStore, WIZARD_STEPS, type ToolStatus } from '../onboarding/onboardingWizard'
import { useHostStore } from '../store/hostStore'
import { keepTabInside } from './focusTrap'

const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const SMALL = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[11px] text-tily-ink hover:bg-tily-green-hover'
const FIELD = 'min-w-0 flex-1 rounded border border-tily-line bg-tily-paper px-2.5 py-1.5 text-[13px] text-tily-ink outline-none focus:border-tily-green'
const SIGN_IN: Record<string, string> = { gh: 'gh auth login', glab: 'glab auth login' }

const handleRootChange = (event: ChangeEvent<HTMLInputElement>) => changeWizardRoot(event.target.value)

const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
  if (event.key === 'Escape') {
    event.preventDefault()
    finishOnboardingWizard()
  } else {
    keepTabInside(event)
  }
}

function Mark({ ok }: { ok: boolean }) {
  return <span className={`w-[14px] shrink-0 text-center ${ok ? 'text-tily-green-deep' : 'text-tily-warning'}`}>{ok ? '✓' : '!'}</span>
}

function ProjectsStep() {
  const edited = useWizardStore((state) => state.root)
  const saved = useHostStore((state) => state.settingsSnapshot?.settings.projectsRoot)
  const listed = useHostStore((state) => state.projectsRoot)
  const root = edited ?? saved ?? listed
  const projects = useHostStore((state) => state.projects)
  const error = useHostStore((state) => state.projectsError)
  return (
    <div className="flex flex-col gap-3 text-[12px] text-tily-ink-soft">
      <p>Le dossier des projets : chacun de ses sous-dossiers est un projet du sélecteur (et ses worktrees, à part).</p>
      <div className="flex items-center gap-2">
        <input aria-label="Dossier des projets" className={FIELD} value={root} spellCheck={false} onChange={handleRootChange} />
        <button type="button" className={SMALL} disabled={!root.trim() || root.trim() === saved} onClick={saveWizardRoot}>
          Enregistrer
        </button>
      </div>
      <p data-wizard-projects={projects.length} className="flex items-center gap-2">
        <Mark ok={!error && projects.length > 0} />
        {error ?? (projects.length > 0 ? `${projects.length} projet${projects.length > 1 ? 's' : ''} trouvé${projects.length > 1 ? 's' : ''}.` : 'Aucun projet trouvé dans ce dossier.')}
      </p>
    </div>
  )
}

function ToolRow({ tool }: { tool: ToolStatus }) {
  const signIn = SIGN_IN[tool.id]
  return (
    <li data-wizard-tool={tool.id} data-found={tool.found ? '' : undefined} className="flex items-center gap-2 py-[2px]">
      <Mark ok={tool.found} />
      <span className="min-w-0 flex-1 text-tily-ink">{tool.label}</span>
      {!tool.found && <span className="font-mono text-[11px] text-tily-muted">{tool.hint}</span>}
      {tool.found && signIn && (
        <button type="button" className={SMALL} data-tip={`Ouvre un onglet et lance « ${signIn} »`} onClick={() => signInForge(signIn)}>
          Se connecter
        </button>
      )}
    </li>
  )
}

function ToolsStep() {
  const tools = useWizardStore((state) => state.tools)
  return (
    <div className="flex flex-col gap-2 text-[12px] text-tily-ink-soft">
      <p>Ce que Tily trouve sur ce poste. gh et glab ne servent qu’aux MR/PR, aux issues et à la CI.</p>
      {tools ? (
        <ul>
          {tools.map((tool) => (
            <ToolRow key={tool.id} tool={tool} />
          ))}
        </ul>
      ) : (
        <p className="text-tily-muted">Recherche des outils…</p>
      )}
      <button type="button" className={`${SMALL} self-start`} onClick={refreshWizardTools}>
        Chercher à nouveau
      </button>
    </div>
  )
}

function ClaudeStep() {
  const snapshot = useHostStore((state) => state.settingsSnapshot)
  const claude = useWizardStore((state) => state.tools?.find((tool) => tool.id === 'claude'))
  const hooks = snapshot?.agents.hooksInstalled ?? false
  const mcp = snapshot?.mcp.installed ?? false
  return (
    <div className="flex flex-col gap-2 text-[12px] text-tily-ink-soft">
      <p className="flex items-center gap-2">
        <Mark ok={claude?.found ?? false} />
        {claude?.found ? 'Claude Code est installé.' : `Claude Code est introuvable : ${claude?.hint ?? '…'}`}
      </p>
      <p data-wizard-hooks={hooks ? 'on' : 'off'} className="flex items-center gap-2">
        <Mark ok={hooks} />
        <span className="flex-1">Suivi des agents : états, notifications, compagnons.</span>
        {!hooks && (
          <button type="button" className={SMALL} data-tip={snapshot ? `Ajoute les hooks de Tily à ${snapshot.agents.settingsFile}` : undefined} onClick={installAgentHooks}>
            Installer
          </button>
        )}
      </p>
      <p data-wizard-mcp={mcp ? 'on' : 'off'} className="flex items-center gap-2">
        <Mark ok={mcp} />
        <span className="flex-1">Pilotage de Tily par Claude : terminaux, navigateur, worktrees, tâches.</span>
        {!mcp && snapshot?.mcp.available && (
          <button type="button" className={SMALL} data-tip={`Déclare le serveur « tily » dans ${snapshot.mcp.configFile}`} onClick={activateMcpServer}>
            Activer
          </button>
        )}
      </p>
      <p className="text-tily-muted">Tily tient l’intégration à jour à chaque démarrage, et chaque Claude qu’il lance reçoit le serveur MCP de cette version.</p>
    </div>
  )
}

function TourStep() {
  const leader = useLeaderText()
  const palette = useShortcutText(Command.Palette)
  const atelier = useShortcutText(Command.Atelier)
  const send = useShortcutText(Command.SendToClaude)
  const review = useShortcutText(Command.ReviewBranch)
  const items = [
    { title: 'Leader et palette', text: `${leader}, puis une touche, lance une commande ; ${palette ?? 'la palette'} les cherche toutes, workspaces et panes compris.` },
    { title: 'Workspaces et worktrees', text: 'Un workspace par sujet, des onglets et des panes dedans ; un worktree par branche, créé et supprimé avec sa base et ses ports.' },
    { title: 'Atelier', text: `${atelier ? `${atelier} : ` : ''}vos tâches confiées à Claude, rangées selon ce qu’elles attendent de vous, et les lots.` },
    { title: 'Montrer et Relire', text: `${send ? `${send} : ` : ''}une sélection, une erreur, un élément de page ou une capture pour Claude ; ${review ?? 'la revue'} relit sa branche, fichier par fichier.` },
  ]
  return (
    <ul className="flex flex-col gap-3 text-[12px]">
      {items.map((item) => (
        <li key={item.title}>
          <div className="font-semibold text-tily-ink">{item.title}</div>
          <p className="text-tily-ink-soft">{item.text}</p>
        </li>
      ))}
    </ul>
  )
}

const STEPS = [ProjectsStep, ToolsStep, ClaudeStep, TourStep]

export function OnboardingWizard() {
  const open = useWizardStore((state) => state.open)
  const step = useWizardStore((state) => state.step)
  if (!open) {
    return null
  }
  const Step = STEPS[step]
  const last = step === WIZARD_STEPS.length - 1
  const handleBack = () => moveWizard(step - 1)
  const handleNext = () => (last ? finishOnboardingWizard() : moveWizard(step + 1))
  return (
    <div className="absolute inset-0 z-40 flex items-start justify-center bg-tily-paper/60 pt-[10vh]">
      <div role="dialog" aria-label="Bienvenue dans Tily" data-onboarding-wizard={step} className="flex w-[600px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={handleKeyDown}>
        <div className="border-b border-tily-line px-4 py-3">
          <h2 className="text-[15px] font-semibold text-tily-ink">Bienvenue dans Tily</h2>
          <p className="text-[12px] text-tily-muted">Réglons l’essentiel en une minute.</p>
          <ol className="mt-2 flex gap-3 text-[11px]">
            {WIZARD_STEPS.map((title, index) => (
              <li key={title} className={index === step ? 'font-semibold text-tily-green-deep' : index < step ? 'text-tily-ink-soft' : 'text-tily-muted'}>
                {String(index + 1).padStart(2, '0')} {title}
                {index < step ? ' ✓' : ''}
              </li>
            ))}
          </ol>
        </div>
        <div className="min-h-[200px] px-4 py-4">
          <Step />
        </div>
        <div className="flex items-center justify-end gap-2 border-t border-tily-line px-4 py-3">
          <button type="button" className={`${SECONDARY} mr-auto`} data-tip="Échap ; à refaire depuis la palette" onClick={finishOnboardingWizard}>
            Passer
          </button>
          {step > 0 && (
            <button type="button" className={SECONDARY} onClick={handleBack}>
              Retour
            </button>
          )}
          <button type="button" className={PRIMARY} autoFocus onClick={handleNext}>
            {last ? 'Terminer' : 'Continuer'}
          </button>
        </div>
      </div>
    </div>
  )
}
