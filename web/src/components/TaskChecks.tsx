import { useCallback, useEffect, useState } from 'react'
import { ForgeCheckState, type ForgeCheck, type ForgeChecks, type MergeRequest } from '../bridge/forgeMessages'
import { loadTaskChecks, sendCheckToClaude } from '../task/taskChecks'

interface TaskChecksProps {
  path: string
  mergeRequest: MergeRequest
  claudePane: string
}

const REFRESH_MS = 60_000
const SECTION = 'text-[11px] font-semibold text-tily-muted uppercase'
const SMALL = 'shrink-0 cursor-pointer rounded border border-tily-line px-[6px] py-[1px] text-[11px] text-tily-ink hover:bg-tily-green-hover'
const ORDER: Record<ForgeCheckState, number> = { [ForgeCheckState.Failure]: 0, [ForgeCheckState.Pending]: 1, [ForgeCheckState.Success]: 2, [ForgeCheckState.Skipped]: 3 }
const MARKS: Record<ForgeCheckState, { mark: string; className: string }> = {
  [ForgeCheckState.Failure]: { mark: '✗', className: 'text-tily-error' },
  [ForgeCheckState.Pending]: { mark: '●', className: 'text-tily-muted' },
  [ForgeCheckState.Success]: { mark: '✓', className: 'text-tily-green-deep' },
  [ForgeCheckState.Skipped]: { mark: '–', className: 'text-tily-muted' },
}

const summaryOf = (checks: ForgeChecks): string => {
  const failed = checks.checks.filter((check) => check.state === ForgeCheckState.Failure)
  const passed = checks.checks.filter((check) => check.state === ForgeCheckState.Success).length
  if (failed.length > 0) {
    return `✗ CI · ${failed.map((check) => check.name).join(', ')}`
  }
  if (checks.overall === ForgeCheckState.Pending) {
    return `● CI en cours · ${passed}/${checks.checks.length}`
  }
  return checks.overall === ForgeCheckState.Success ? `✓ CI · ${passed} contrôle${passed > 1 ? 's' : ''} réussi${passed > 1 ? 's' : ''}` : 'CI sans contrôle bloquant'
}

function CheckRow({ check, onSend }: { check: ForgeCheck; onSend: (check: ForgeCheck) => void }) {
  const mark = MARKS[check.state]
  return (
    <li data-check={check.name} className="flex items-center gap-2 py-[2px] text-[12px]">
      <span className={`w-[10px] shrink-0 text-center ${mark.className}`}>{mark.mark}</span>
      <span className="min-w-0 flex-1 truncate text-tily-ink-soft" data-tip={check.url || undefined}>
        {check.state === ForgeCheckState.Failure ? `Job « ${check.name} » en échec` : check.name}
      </span>
      {check.state === ForgeCheckState.Failure && (
        <button type="button" className={SMALL} data-tip="La fin du journal du job, dans « Envoyer à Claude »" onClick={() => onSend(check)}>
          Envoyer le job à Claude
        </button>
      )}
    </li>
  )
}

export function TaskChecks({ path, mergeRequest, claudePane }: TaskChecksProps) {
  const [checks, setChecks] = useState<ForgeChecks | null>(null)
  const [error, setError] = useState<string | null>(null)

  const refresh = useCallback(
    () =>
      loadTaskChecks(path, mergeRequest.number).then(
        (loaded) => {
          setChecks(loaded)
          setError(null)
        },
        (failure: Error) => setError(failure.message),
      ),
    [path, mergeRequest.number],
  )

  useEffect(() => {
    void refresh()
    const timer = window.setInterval(() => void refresh(), REFRESH_MS)
    return () => window.clearInterval(timer)
  }, [refresh])

  const handleSend = (check: ForgeCheck) => void sendCheckToClaude(claudePane, path, mergeRequest, check)
  const sorted = [...(checks?.checks ?? [])].sort((a, b) => ORDER[a.state] - ORDER[b.state] || a.name.localeCompare(b.name))

  return (
    <div data-task-checks="">
      <div className="flex items-center gap-2">
        <span className={`${SECTION} flex-1`}>CI de {mergeRequest.reference}</span>
        <button type="button" className={SMALL} data-tip="Relire l’état de la CI" onClick={() => void refresh()}>
          ↻
        </button>
      </div>
      {error && <p className="mt-1 text-[12px] text-tily-error">{error}</p>}
      {!error && !checks && <p className="mt-1 text-[12px] text-tily-muted">Lecture de la CI…</p>}
      {!error && checks && checks.checks.length === 0 && <p className="mt-1 text-[12px] text-tily-muted">Aucun contrôle de CI sur cette MR.</p>}
      {!error && checks && checks.checks.length > 0 && (
        <>
          <p className={`mt-1 text-[12px] ${checks.overall === ForgeCheckState.Failure ? 'text-tily-error' : 'text-tily-ink'}`}>{summaryOf(checks)}</p>
          <ul className="mt-1">
            {sorted.map((check) => (
              <CheckRow key={`${check.name}-${check.url}`} check={check} onSend={handleSend} />
            ))}
          </ul>
        </>
      )}
    </div>
  )
}
