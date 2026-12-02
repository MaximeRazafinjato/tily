import { batchStates } from './batches'
import { TrialOutcome, type Batch, type BatchTrialResult } from './session'
import { branchOfTitle, type TaskEntry } from './tasks'

export const MIN_TRIAL_BRANCHES = 2

export const TRIAL_OUTCOME_LABELS: Record<TrialOutcome, string> = {
  [TrialOutcome.Merged]: 'fusionnée',
  [TrialOutcome.Included]: 'déjà dans la base',
  [TrialOutcome.Conflict]: 'en conflit',
  [TrialOutcome.Missing]: 'introuvable',
  [TrialOutcome.Failed]: 'fusion impossible',
}

export const trialBranches = (batch: Batch, entries: TaskEntry[]): string[] => {
  const states = batchStates(batch, entries)
  return batch.tasks.flatMap((task) => {
    const state = states.get(task.id)
    return task.branch && state?.ready && !state.merged ? [task.branch] : []
  })
}

export const trialBranchOf = (batch: Batch): string => branchOfTitle(`essai ${batch.title}`)

export const trialTitleOf = (batch: Batch, branch: string): string => batch.tasks.find((task) => task.branch === branch)?.title ?? branch

export const trialSummary = (results: BatchTrialResult[]): string => {
  const merged = results.filter((result) => result.outcome === TrialOutcome.Merged || result.outcome === TrialOutcome.Included).length
  const blocked = results.length - merged
  return `${merged} branche${merged > 1 ? 's' : ''} réunie${merged > 1 ? 's' : ''}${blocked > 0 ? `, ${blocked} en échec` : ''}`
}

const resultLine = (batch: Batch, result: BatchTrialResult): string => {
  const files = result.files.length > 0 ? ` (${result.files.join(', ')})` : ''
  const message = result.message ? ` : ${result.message}` : ''
  return `- « ${trialTitleOf(batch, result.branch)} » (${result.branch}) : ${TRIAL_OUTCOME_LABELS[result.outcome]}${files}${message}`
}

export const trialPrompt = (batch: Batch, base: string, results: BatchTrialResult[]): string =>
  [
    `Tu es dans le worktree d’essai du lot « ${batch.title} ». Tily y a fusionné localement, sur ${base}, les branches prêtes des tâches du lot :`,
    ...results.map((result) => resultLine(batch, result)),
    '',
    'Installe les dépendances si besoin, construis le projet et lance ses tests. Signale ce qui casse et quelles tâches du lot sont en cause, ainsi que les conflits de ports ou de configuration entre elles.',
    'Ne modifie pas le code, ne commite rien et ne pousse rien : ce worktree ne sert qu’à l’essai.',
  ].join('\n')
