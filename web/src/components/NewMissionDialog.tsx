import { useEffect, useRef, type ChangeEvent, type KeyboardEvent, type PointerEvent } from 'react'
import { useShallow } from 'zustand/react/shallow'
import { startMission } from '../atelier/missionActions'
import { MissionAutonomy, MissionKind } from '../model/session'
import { useAtelierStore, type MissionDraft } from '../store/atelierStore'
import { keepTabInside } from './focusTrap'
import { installMcpServer } from '../mcp/mcpRequests'
import { useHostStore } from '../store/hostStore'
import { BypassPromptChoice } from './BypassPromptChoice'
import { MissionRecurrenceFields } from './MissionRecurrenceFields'
import type { RecurrenceDraft } from '../model/missions'

const TITLE = 'Nouvelle mission'
const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const FIELD = 'w-full rounded border border-tily-line bg-tily-paper px-2.5 py-1.5 text-[13px] text-tily-ink outline-none focus:border-tily-green'
const LABEL = 'mb-1 block text-[11px] text-tily-muted'
const CHOICE = 'cursor-pointer rounded border px-[10px] py-[4px] text-[12px]'

const KINDS: { kind: MissionKind; label: string; tip: string }[] = [
  { kind: MissionKind.Research, label: 'Recherche et collecte', tip: 'Chercher, compiler, livrer un rapport, un CSV ou un tableau' },
  { kind: MissionKind.Tool, label: 'Construire un outil', tip: 'Développer une application ou un script dans le dossier de la mission' },
]

const AUTONOMIES: { autonomy: MissionAutonomy; label: string; tip: string }[] = [
  { autonomy: MissionAutonomy.All, label: 'Tout, commandes comprises', tip: 'Les agents agissent sans demander (--permission-mode bypassPermissions)' },
  { autonomy: MissionAutonomy.Edits, label: 'Modifications sans demander', tip: 'Les commandes restent sur demande (--permission-mode acceptEdits)' },
  { autonomy: MissionAutonomy.Ask, label: 'Tout sur demande', tip: 'Chaque action demande votre accord dans le terminal de l’agent' },
]

const change = (patch: Partial<MissionDraft>) => useAtelierStore.getState().changeDraft(patch)
const closeDraft = () => useAtelierStore.getState().closeDraft()
const handleTitle = (event: ChangeEvent<HTMLInputElement>) => change({ title: event.target.value })
const handleObjective = (event: ChangeEvent<HTMLTextAreaElement>) => change({ objective: event.target.value })
const handleRecurrence = (patch: Partial<RecurrenceDraft>) => {
  const draft = useAtelierStore.getState().draft
  if (draft) {
    change({ recurrence: { ...draft.recurrence, ...patch } })
  }
}
const handleTrustRoot = (event: ChangeEvent<HTMLInputElement>) => change({ trustRoot: event.target.checked })
const handleSkipBypass = (event: ChangeEvent<HTMLInputElement>) => change({ skipBypassPrompt: event.target.checked })
const handleStart = () => void startMission()

const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
  if (event.target === event.currentTarget) {
    closeDraft()
  }
}

const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
  if (event.key === 'Escape') {
    event.preventDefault()
    closeDraft()
  } else if (event.key === 'Enter' && event.ctrlKey) {
    event.preventDefault()
    void startMission()
  } else {
    keepTabInside(event)
  }
}

function Choice({ label, tip, on, onPick }: { label: string; tip: string; on: boolean; onPick: () => void }) {
  return (
    <button type="button" role="radio" aria-checked={on} data-tip={tip} className={`${CHOICE} ${on ? 'border-tily-green bg-tily-green-soft text-tily-ink' : 'border-tily-line text-tily-ink-soft hover:bg-tily-green-hover'}`} onClick={onPick}>
      {label}
    </button>
  )
}

function NewMissionContent({ draft }: { draft: MissionDraft }) {
  const { error, starting, root } = useAtelierStore(useShallow((state) => ({ error: state.error, starting: state.starting, root: state.root })))
  const mcp = useHostStore((state) => state.settingsSnapshot?.mcp)
  const titleRef = useRef<HTMLInputElement>(null)

  useEffect(() => {
    titleRef.current?.focus()
  }, [])

  return (
    <div className="absolute inset-0 z-40 flex items-start justify-center bg-tily-paper/60 pt-[8vh]" onPointerDown={handleBackdropPointerDown}>
      <div role="dialog" aria-label={TITLE} className="flex max-h-[84vh] w-[640px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={handleKeyDown}>
        <div className="border-b border-tily-line px-4 py-3">
          <h2 className="text-[15px] font-semibold text-tily-ink">{TITLE}</h2>
        </div>
        <div className="flex min-h-0 flex-1 flex-col gap-3 overflow-y-auto px-4 py-4">
          <div>
            <label className={LABEL} htmlFor="mission-title">
              Titre
            </label>
            <input id="mission-title" ref={titleRef} className={FIELD} value={draft.title} placeholder="Offres d’emploi .NET dans le monde" onChange={handleTitle} />
          </div>
          <div>
            <label className={LABEL} htmlFor="mission-objective">
              Objectif — ce que le chef d’orchestre doit obtenir
            </label>
            <textarea
              id="mission-objective"
              rows={7}
              className={`${FIELD} resize-y`}
              value={draft.objective}
              placeholder="Trouver les offres de développeur .NET senior dans le monde, télétravail apprécié ; livrer un CSV dédoublonné et un rapport par pays."
              onChange={handleObjective}
            />
          </div>
          <div>
            <span className={LABEL}>Type</span>
            <div role="radiogroup" aria-label="Type de mission" className="flex flex-wrap gap-2">
              {KINDS.map((entry) => (
                <Choice key={entry.kind} label={entry.label} tip={entry.tip} on={draft.kind === entry.kind} onPick={() => change({ kind: entry.kind })} />
              ))}
            </div>
          </div>
          <div>
            <span className={LABEL}>Autonomie des agents</span>
            <div role="radiogroup" aria-label="Autonomie des agents" className="flex flex-wrap gap-2">
              {AUTONOMIES.map((entry) => (
                <Choice key={entry.autonomy} label={entry.label} tip={entry.tip} on={draft.autonomy === entry.autonomy} onPick={() => change({ autonomy: entry.autonomy })} />
              ))}
            </div>
          </div>
          <div>
            <span className={LABEL}>Relancer la mission</span>
            <MissionRecurrenceFields value={draft.recurrence} onChange={handleRecurrence} />
          </div>
          {mcp && (!mcp.installed || mcp.error) && (
            <div data-atelier-mcp="" className="flex items-start gap-3 rounded border border-tily-warning/60 bg-tily-paper px-3 py-2 text-[12px] text-tily-ink-soft">
              <span className="flex-1">
                Le serveur MCP de Tily {mcp.installed ? `ne répond pas : ${mcp.error}` : 'est désactivé'}. Sans lui, le chef d’orchestre ne peut pas lancer d’agents ni suivre la mission : il fera tout le travail seul.
              </span>
              {mcp.available && !mcp.installed && (
                <button type="button" className={SECONDARY} data-tip={`Déclarer le serveur « tily » dans ${mcp.configFile}`} onClick={installMcpServer}>
                  Activer
                </button>
              )}
            </div>
          )}
          {root && !root.trusted && (
            <label data-atelier-trust="" className="flex cursor-pointer items-start gap-2 rounded border border-tily-line bg-tily-paper px-3 py-2 text-[12px] text-tily-ink-soft">
              <input type="checkbox" className="mt-[2px] accent-tily-green" checked={draft.trustRoot} onChange={handleTrustRoot} />
              <span>
                Approuver le dossier de l’Atelier dans Claude Code : <span className="text-tily-ink">{root.path}</span>. Sinon, Claude Code demande à chaque nouvelle mission s’il peut faire confiance à son dossier, réponse « No, exit » proposée par défaut, et le chef
                ne démarre qu’après votre « Yes ». Tily ne fait qu’écrire cette approbation dans ~/.claude.json, comme la documentation de Claude Code l’indique ; elle couvre les missions de ce dossier, rien d’autre.
              </span>
            </label>
          )}
          {draft.autonomy === MissionAutonomy.All && <BypassPromptChoice checked={draft.skipBypassPrompt} onChange={handleSkipBypass} />}
          {error && <p className="text-[12px] text-tily-error">{error}</p>}
        </div>
        <div className="flex items-center justify-end gap-2 border-t border-tily-line px-4 py-3">
          <button type="button" className={SECONDARY} data-tip="Échap" onClick={closeDraft}>
            Annuler
          </button>
          <button type="button" className={PRIMARY} data-tip="Ctrl+Entrée" disabled={starting} onClick={handleStart}>
            {starting ? 'Préparation…' : 'Lancer la mission'}
          </button>
        </div>
      </div>
    </div>
  )
}

export function NewMissionDialog() {
  const draft = useAtelierStore((state) => state.draft)
  return draft ? <NewMissionContent draft={draft} /> : null
}
