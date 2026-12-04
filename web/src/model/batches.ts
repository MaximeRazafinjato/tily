import type { Batch, BatchTask, Session, Workspace } from './session'
import { TASK_BRIEF_MAX, TASK_TITLE_MAX, TaskStatus, type TaskEntry } from './tasks'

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

const READY = new Set([TaskStatus.ToReview, TaskStatus.InMergeRequest, TaskStatus.Merged])
const READY_FOR_AUTOMATIC_START = new Set([TaskStatus.InMergeRequest, TaskStatus.Merged])

export interface BatchTaskState {
  status?: TaskStatus
  ready: boolean
  merged: boolean
  startable: boolean
  base: string
  waiting: string[]
}

export const batchStates = (batch: Batch, entries: TaskEntry[], automatic = false): Map<string, BatchTaskState> => {
  const readyStatuses = automatic ? READY_FOR_AUTOMATIC_START : READY
  const states = new Map<string, BatchTaskState>()
  for (const task of batch.tasks) {
    const status = task.branch ? entries.find((entry) => entry.workspace.task?.branch === task.branch && entry.workspace.task?.repository === batch.repository)?.status : undefined
    const dependencies = task.after.flatMap((id) => {
      const dependency = batch.tasks.find((candidate) => candidate.id === id)
      return dependency ? [{ task: dependency, state: states.get(id) }] : []
    })
    const notReady = dependencies.filter((dependency) => !dependency.state?.ready).map((dependency) => dependency.task.title)
    const unmerged = dependencies.filter((dependency) => dependency.state?.ready && !dependency.state.merged)
    states.set(task.id, {
      status,
      ready: status !== undefined && readyStatuses.has(status),
      merged: status === TaskStatus.Merged,
      startable: !task.started && notReady.length === 0 && unmerged.length <= 1,
      base: unmerged[0]?.task.branch ?? '',
      waiting: notReady.length > 0 ? notReady : unmerged.length > 1 ? unmerged.map((dependency) => dependency.task.title) : [],
    })
  }
  return states
}

export const readyTasksOf = (batch: Batch, entries: TaskEntry[], automatic = false): { taskId: string; base: string }[] => {
  if (!batch.tasks.some((task) => task.started)) {
    return []
  }
  const states = batchStates(batch, entries, automatic)
  return batch.tasks.flatMap((task) => {
    const state = states.get(task.id)
    return state?.startable ? [{ taskId: task.id, base: state.base }] : []
  })
}

export interface BatchTaskEdit {
  title: string
  brief: string
  zones: string[]
  after: string[]
}

export const parseZones = (text: string): { zones: string[] } | { error: string } => {
  const zones = [...new Set(text.split(/[,·]/).map((zone) => zone.trim()).filter(Boolean))]
  if (zones.length > MAX_ZONES) {
    return failure(`${MAX_ZONES} zones au plus par tâche.`)
  }
  const long = zones.find((zone) => zone.length > MAX_ZONE_CHARS)
  return long ? failure(`La zone « ${long.slice(0, 20)}… » dépasse ${MAX_ZONE_CHARS} caractères.`) : { zones }
}

const edited = (edit: BatchTaskEdit, earlier: Set<string>) => ({
  title: edit.title.trim().slice(0, TASK_TITLE_MAX),
  brief: edit.brief.trim().slice(0, TASK_BRIEF_MAX),
  zones: edit.zones,
  after: [...new Set(edit.after)].filter((id) => earlier.has(id)),
})

export const withEditedTask = (tasks: BatchTask[], id: string, edit: BatchTaskEdit): BatchTask[] => {
  const earlier = new Set(tasks.slice(0, tasks.findIndex((task) => task.id === id)).map((task) => task.id))
  return tasks.map((task) => (task.id === id && !task.started ? { ...task, ...edited(edit, earlier) } : task))
}

export const withAddedTask = (tasks: BatchTask[], id: string, edit: BatchTaskEdit): BatchTask[] =>
  tasks.length >= MAX_BATCH_TASKS ? tasks : [...tasks, { id, ...edited(edit, new Set(tasks.map((task) => task.id))), started: false }]

export const withoutTask = (tasks: BatchTask[], id: string): BatchTask[] => {
  const removed = tasks.find((task) => task.id === id)
  if (!removed || removed.started || tasks.length <= 1) {
    return tasks
  }
  return tasks
    .filter((task) => task.id !== id)
    .map((task) => (task.after.includes(id) ? { ...task, after: [...new Set([...task.after.filter((dependency) => dependency !== id), ...removed.after])] } : task))
}

export const batchGroupId = (batch: Batch): string => `lot-${batch.id}`

export const placeInBatchGroup = (session: Session, workspace: Workspace, group: string | undefined): void => {
  const batch = group ? session.batches?.find((candidate) => batchGroupId(candidate) === group) : undefined
  if (!group || !batch) {
    session.workspaces.push(workspace)
    return
  }
  if (!session.groups.some((candidate) => candidate.id === group)) {
    session.groups.push({ id: group, name: `Lot · ${batch.title}`, collapsed: false })
  }
  const last = session.workspaces.map((candidate) => candidate.group).lastIndexOf(group)
  session.workspaces.splice(last < 0 ? session.workspaces.length : last + 1, 0, { ...workspace, group })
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
