import type { BatchTask } from './session'
import { TASK_BRIEF_MAX, TASK_TITLE_MAX } from './tasks'

export const MIN_BATCH_TASKS = 2
export const MAX_BATCH_TASKS = 12
const MAX_ZONES = 10
const MAX_ZONE_CHARS = 60

const failure = (error: string) => ({ error })

const textOf = (value: unknown): string => (typeof value === 'string' ? value.trim() : '')

export const parseProposal = (raw: string, newId: () => string): { tasks: BatchTask[] } | { error: string } => {
  let parsed: unknown
  try {
    parsed = JSON.parse(raw)
  } catch {
    return failure('tasks n’est pas un JSON lisible : donnez un tableau de tâches.')
  }
  if (!Array.isArray(parsed) || parsed.length < MIN_BATCH_TASKS || parsed.length > MAX_BATCH_TASKS) {
    return failure(`tasks doit être un tableau de ${MIN_BATCH_TASKS} à ${MAX_BATCH_TASKS} tâches.`)
  }
  const ids = parsed.map(() => newId())
  const tasks: BatchTask[] = []
  for (const [index, item] of parsed.entries()) {
    const entry = (typeof item === 'object' && item !== null ? item : {}) as Record<string, unknown>
    const title = textOf(entry.title)
    const brief = textOf(entry.brief)
    if (!title || title.length > TASK_TITLE_MAX || !brief || brief.length > TASK_BRIEF_MAX) {
      return failure(`Tâche ${index + 1} : donnez un titre (${TASK_TITLE_MAX} caractères au plus) et un brief.`)
    }
    const after = Array.isArray(entry.after) ? entry.after : []
    if (after.some((number) => typeof number !== 'number' || !Number.isInteger(number) || number < 1 || number > index)) {
      return failure(index === 0 ? "Tâche 1 : la première tâche ne peut dépendre d’aucune autre." : `Tâche ${index + 1} : « after » ne peut citer que des tâches placées avant elle (1 à ${index}).`)
    }
    const zones = (Array.isArray(entry.zones) ? entry.zones : []).map(textOf).filter((zone) => zone && zone.length <= MAX_ZONE_CHARS).slice(0, MAX_ZONES)
    tasks.push({ id: ids[index], title, brief, after: [...new Set(after as number[])].map((number) => ids[number - 1]), zones, started: false })
  }
  return { tasks }
}

export const wavesOf = (tasks: BatchTask[]): number[] => {
  const waves = new Map<string, number>()
  return tasks.map((task) => {
    const wave = 1 + Math.max(0, ...task.after.map((id) => waves.get(id) ?? 0))
    waves.set(task.id, wave)
    return wave
  })
}

export const overlapsOf = (tasks: BatchTask[], waves: number[]): Map<string, { title: string; zone: string }[]> => {
  const overlaps = new Map<string, { title: string; zone: string }[]>()
  tasks.forEach((task, index) => {
    const found = tasks.flatMap((other, otherIndex) =>
      otherIndex !== index && waves[otherIndex] === waves[index]
        ? task.zones.filter((zone) => other.zones.some((candidate) => candidate.toLowerCase() === zone.toLowerCase())).map((zone) => ({ title: other.title, zone }))
        : [],
    )
    if (found.length > 0) {
      overlaps.set(task.id, found)
    }
  })
  return overlaps
}

export const batchTitleOf = (need: string): string => {
  const first = need.trim().split(/\r?\n/)[0].replace(/[.!?…]+$/, '').trim()
  return first.length > 60 ? `${first.slice(0, 59)}…` : first
}

export const plannerPrompt = (title: string, need: string): string =>
  [
    `Tu es le planificateur de Tily pour le lot « ${title} ». Besoin :`,
    need.trim(),
    'Découpe ce besoin en 2 à 12 tâches qu’un Claude mènera chacune seul, dans son propre worktree, en parallèle autant que possible. Lis le code pour connaître les zones touchées (modules, dossiers) ; ne modifie rien.',
    'Pour chaque tâche : un titre court, un brief autonome (ce qu’il faut faire, ce qui est attendu, comment vérifier), ses dépendances (les tâches qui doivent être prêtes avant elle) et ses zones.',
    'Propose le lot avec l’outil tily_lot_propose. L’utilisateur le relira en vagues avant tout démarrage ; s’il te demande des changements, propose de nouveau.',
  ].join('\n\n')
