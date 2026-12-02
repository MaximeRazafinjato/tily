import { trialWorkspaceOf } from '../batch/batchTrial'
import { TRIAL_OUTCOME_LABELS, trialTitleOf } from '../model/batchTrial'
import { TrialOutcome, type Batch } from '../model/session'
import { joinTask } from '../task/atelierActions'

const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover'

const OUTCOME_COLORS: Record<TrialOutcome, string> = {
  [TrialOutcome.Merged]: 'text-tily-green-deep',
  [TrialOutcome.Included]: 'text-tily-muted',
  [TrialOutcome.Conflict]: 'text-tily-warning',
  [TrialOutcome.Missing]: 'text-tily-error',
  [TrialOutcome.Failed]: 'text-tily-error',
}

const timeOf = (iso: string | undefined): string => (iso ? ` · ${new Date(iso).toLocaleTimeString('fr-FR', { hour: '2-digit', minute: '2-digit' })}` : '')

export function BatchTrialReport({ batch }: { batch: Batch }) {
  const trial = batch.trial
  if (!trial || trial.results.length === 0) {
    return null
  }
  const workspace = trialWorkspaceOf(batch)
  const handleOpen = () => {
    if (workspace) {
      joinTask(workspace)
    }
  }

  return (
    <div data-batch-trial="" className="flex flex-col gap-[2px] rounded border border-tily-line px-2 py-[6px]">
      <div className="flex items-center gap-2">
        <span className="min-w-0 flex-1 truncate text-[12px] font-semibold text-tily-ink">
          Essai d’intégration sur {trial.base}
          {timeOf(trial.ranAtUtc)}
        </span>
        {workspace && (
          <button type="button" className={ACTION} data-tip="Rejoint le Claude qui construit et teste l’ensemble" onClick={handleOpen}>
            Ouvrir l’essai
          </button>
        )}
      </div>
      {trial.results.map((result) => (
        <div key={result.branch} data-trial-branch={result.branch} className="text-[11px]">
          <span className="text-tily-ink">{trialTitleOf(batch, result.branch)}</span>
          <span className={OUTCOME_COLORS[result.outcome]}> · {TRIAL_OUTCOME_LABELS[result.outcome]}</span>
          {result.files.length > 0 && <span className="font-mono text-tily-muted"> · {result.files.join(' · ')}</span>}
          {result.message && <span className="text-tily-muted"> · {result.message}</span>}
        </div>
      ))}
      <p className="mt-1 text-[11px] text-tily-muted">Claude construit et teste l’ensemble dans « Essai · {batch.title} » ; sa réponse se lit dans ce workspace.</p>
    </div>
  )
}
