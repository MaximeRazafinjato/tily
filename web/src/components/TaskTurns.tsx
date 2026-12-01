import { useEffect, useState } from 'react'
import type { AgentTurn } from '../bridge/turnsMessages'
import { loadTurns, redoTurn, undoTurn, useTurnsStore } from '../task/agentTurns'
import { openTurnReview } from '../review/reviewActions'

interface TaskTurnsProps {
  path: string
  agentPane: string | null
}

const SECTION = 'text-[11px] font-semibold text-tily-muted uppercase'
const SMALL = 'cursor-pointer rounded border px-[8px] py-[2px] text-[11px]'
const MINUTE_MS = 60_000

const timeOf = (iso: string): string => new Date(iso).toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' }).replace(':', ' h ')

const durationOf = (turn: AgentTurn): string => {
  if (!turn.endedAtUtc) {
    return 'en cours'
  }
  const minutes = Math.round((Date.parse(turn.endedAtUtc) - Date.parse(turn.startedAtUtc)) / MINUTE_MS)
  return minutes < 1 ? 'moins d’une min' : `${minutes} min`
}

const statsOf = (turn: AgentTurn): string => {
  const added = turn.files.reduce((total, file) => total + file.added, 0)
  const removed = turn.files.reduce((total, file) => total + file.removed, 0)
  const files = turn.files.length === 1 ? '1 fichier' : `${turn.files.length} fichiers`
  return `+${added} −${removed} · ${files}`
}

function TurnRow({ turn, path, agentPane }: { turn: AgentTurn; path: string; agentPane: string | null }) {
  const [confirming, setConfirming] = useState(false)
  const [notify, setNotify] = useState(true)
  const [busy, setBusy] = useState(false)
  const ended = Boolean(turn.endedAtUtc)
  const handleUndo = async () => {
    setBusy(true)
    await undoTurn(path, turn, notify ? agentPane : null)
    setBusy(false)
    setConfirming(false)
  }
  const handleRedo = async () => {
    setBusy(true)
    await redoTurn(path, turn)
    setBusy(false)
  }
  return (
    <li data-turn={turn.number} className={`rounded border border-tily-line px-2 py-[6px] ${turn.undone ? 'opacity-70' : ''}`}>
      <div className="flex items-baseline gap-2 text-[12px]">
        <span className="font-semibold text-tily-ink">Tour {turn.number}</span>
        <span className="min-w-0 flex-1 truncate text-[11px] text-tily-muted">
          {timeOf(turn.startedAtUtc)} · {durationOf(turn)}
          {ended ? ` · ${statsOf(turn)}` : ''}
          {turn.undone ? ' · annulé' : ''}
        </span>
      </div>
      {turn.summary && <p className="mt-1 line-clamp-2 text-[11px] text-tily-ink-soft" data-tip={turn.summary}>« {turn.summary} »</p>}
      {ended && turn.files.length > 0 && (
        <p className="mt-1 truncate font-mono text-[10px] text-tily-muted" data-tip={turn.files.map((file) => `${file.status} ${file.path} +${file.added} −${file.removed}`).join('\n')}>
          {turn.files.map((file) => file.path).join(' · ')}
        </p>
      )}
      {ended && turn.files.length > 0 && !confirming && (
        <div className="mt-[6px] flex gap-2">
          {turn.after && (
            <button type="button" className={`${SMALL} border-tily-line text-tily-ink hover:bg-tily-green-hover`} data-tip="La revue limitée à ce tour" onClick={() => openTurnReview(agentPane, path, { from: turn.before, to: turn.after!, label: `tour ${turn.number}` })}>
              Diff du tour
            </button>
          )}
          {turn.undone ? (
            <button type="button" className={`${SMALL} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`} disabled={busy} onClick={() => void handleRedo()}>
              Rétablir
            </button>
          ) : (
            <button type="button" className={`${SMALL} border-tily-line text-tily-ink hover:bg-tily-green-hover`} onClick={() => setConfirming(true)}>
              Annuler ce tour…
            </button>
          )}
        </div>
      )}
      {confirming && (
        <div className="mt-[6px] flex flex-col gap-[6px] rounded bg-tily-paper p-2 text-[11px] text-tily-ink-soft">
          <span>
            {turn.files.length === 1 ? '1 fichier revient' : `${turn.files.length} fichiers reviennent`} à son état d’avant ce tour. Le tour annulé reste rétablissable.
          </span>
          <label className="flex items-center gap-2">
            <input type="checkbox" className="accent-tily-green" checked={notify && agentPane !== null} disabled={agentPane === null} onChange={(event) => setNotify(event.target.checked)} />
            Prévenir Claude
          </label>
          <div className="flex justify-end gap-2">
            <button type="button" className={`${SMALL} border-tily-line text-tily-ink hover:bg-tily-green-hover`} onClick={() => setConfirming(false)}>
              Garder
            </button>
            <button type="button" className={`${SMALL} border-tily-error text-tily-error hover:bg-tily-green-hover`} disabled={busy} onClick={() => void handleUndo()}>
              Annuler le tour
            </button>
          </div>
        </div>
      )}
    </li>
  )
}

export function TaskTurns({ path, agentPane }: TaskTurnsProps) {
  const turns = useTurnsStore((state) => state.byPath[path])

  useEffect(() => {
    void loadTurns(path)
  }, [path])

  return (
    <div data-task-turns="">
      <div className={SECTION}>Tours {turns?.length ? turns.length : ''}</div>
      {!turns?.length && <p className="mt-1 text-[12px] text-tily-muted">Chaque prompt envoyé à Claude devient un tour : ce qu’il a changé, et la possibilité de l’annuler.</p>}
      <ul className="mt-1 flex flex-col gap-[6px]">
        {[...(turns ?? [])].reverse().map((turn) => (
          <TurnRow key={turn.id} turn={turn} path={path} agentPane={agentPane} />
        ))}
      </ul>
    </div>
  )
}
