import { create } from 'zustand'
import { textArgument, type McpArguments } from '../mcp/mcpArguments'
import { batchTitleOf, parseProposal, plannerPrompt, wavesOf } from '../model/batches'
import { activeWorkspace, type Batch, type BatchTask } from '../model/session'
import { branchOfTitle } from '../model/tasks'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { TaskSource, type TaskDraft } from '../store/taskStore'
import { activeTaskFolder, repositoryOf } from '../task/taskActions'
import { queueTaskDraft } from '../task/taskQueue'
import { startBackgroundClaude } from '../terminal/backgroundClaude'

const MAX_BATCHES = 10
const PLANNER_LABEL = 'Planificateur'
const PLANNER_COMMAND = 'claude --permission-mode default --allowedTools "Read" "Grep" "Glob" "Bash(git log:*)" "Bash(git ls-files:*)" "mcp__tily__tily_lot_propose"'

interface SplitDraft {
  need: string
  repository: string
  project: string
  error: string | null
}

interface BatchState {
  draft: SplitDraft | null
  selected: string | null
  setDraft: (draft: SplitDraft | null) => void
  select: (id: string | null) => void
}

export const useBatchStore = create<BatchState>()((set) => ({
  draft: null,
  selected: null,
  setDraft: (draft) => set({ draft }),
  select: (selected) => set({ selected }),
}))

const newId = (): string => crypto.randomUUID().replace(/-/g, '')

const changeDraft = (patch: Partial<SplitDraft>): void => {
  const { draft, setDraft } = useBatchStore.getState()
  if (draft) {
    setDraft({ ...draft, ...patch })
  }
}

const changeBatch = (id: string, change: (batch: Batch) => void): void =>
  useSessionStore.getState().change((session) => {
    const batch = session.batches?.find((candidate) => candidate.id === id)
    if (batch) {
      change(batch)
    }
  })

export const openSplitNeed = (): void => {
  const folder = activeTaskFolder()
  if (!folder) {
    useHostStore.getState().setStatus('Aucun pane actif : ouvrez un terminal dans le dépôt à découper.')
    return
  }
  useBatchStore.getState().setDraft({ need: '', repository: '', project: '', error: null })
  void repositoryOf(folder).then(
    (found) => changeDraft(found),
    (error: Error) => changeDraft({ error: error.message }),
  )
}

export const changeSplitNeed = (need: string): void => changeDraft({ need })

export const closeSplitNeed = (): void => useBatchStore.getState().setDraft(null)

export const startSplit = (): void => {
  const { draft, select } = useBatchStore.getState()
  const session = useSessionStore.getState().session
  const workspace = session ? activeWorkspace(session) : undefined
  if (!draft || !workspace) {
    return
  }
  if (!draft.need.trim() || !draft.repository) {
    changeDraft({ error: 'Décrivez le besoin à découper.' })
    return
  }
  if ((session?.batches ?? []).length >= MAX_BATCHES) {
    changeDraft({ error: `${MAX_BATCHES} lots au plus : supprimez-en un dans l’Atelier.` })
    return
  }
  const batch: Batch = { id: newId(), title: batchTitleOf(draft.need) || 'Lot', need: draft.need.trim(), repository: draft.repository, project: draft.project, tasks: [], createdAtUtc: new Date().toISOString() }
  const planner = startBackgroundClaude(workspace.id, draft.repository, PLANNER_LABEL, PLANNER_COMMAND, plannerPrompt(batch.title, batch.need))
  useSessionStore.getState().change((current) => {
    current.batches = [...(current.batches ?? []), { ...batch, planner: planner.id }]
  })
  closeSplitNeed()
  select(batch.id)
  useHostStore.getState().setStatus(`Le planificateur découpe « ${batch.title} » dans l’onglet « ${PLANNER_LABEL} » : le lot s’affichera dans l’Atelier.`)
}

export const proposeLot = (values: McpArguments, caller: string | undefined): unknown => {
  const batch = useSessionStore.getState().session?.batches?.find((candidate) => candidate.planner && candidate.planner === caller)
  if (!batch) {
    throw new Error('Seul le planificateur d’un lot peut proposer ses tâches : lancez « Découper un besoin » dans l’Atelier.')
  }
  if (batch.tasks.some((task) => task.started)) {
    throw new Error('Une vague de ce lot a déjà démarré : le lot ne peut plus être remplacé.')
  }
  const parsed = parseProposal(textArgument(values, 'tasks') ?? '', newId)
  if ('error' in parsed) {
    throw new Error(parsed.error)
  }
  changeBatch(batch.id, (current) => {
    current.tasks = parsed.tasks
  })
  const waves = Math.max(...wavesOf(parsed.tasks))
  return { message: `Lot proposé : ${parsed.tasks.length} tâches en ${waves} vague${waves > 1 ? 's' : ''}. L’utilisateur le relit dans l’Atelier avant tout démarrage.` }
}

const draftOf = (batch: Batch, task: BatchTask): TaskDraft => {
  const after = task.after.map((id) => batch.tasks.find((candidate) => candidate.id === id)?.title).filter(Boolean)
  const context = [`Tâche du lot « ${batch.title} ».`, ...(after.length > 0 ? [`Elle suit : ${after.map((title) => `« ${title} »`).join(', ')}.`] : [])].join(' ')
  return {
    title: task.title,
    brief: `${task.brief}\n\n${context}`,
    branch: branchOfTitle(task.title),
    branchEdited: true,
    repository: batch.repository,
    project: batch.project,
    base: '',
    planFirst: false,
    install: true,
    database: true,
    source: TaskSource.Text,
    issue: null,
    template: null,
  }
}

export const nextWave = (batch: Batch): number | null => {
  const waves = wavesOf(batch.tasks)
  const pending = batch.tasks.map((task, index) => (task.started ? Infinity : waves[index]))
  const wave = Math.min(...pending)
  return Number.isFinite(wave) ? wave : null
}

export const startBatchWave = (id: string): void => {
  const batch = useSessionStore.getState().session?.batches?.find((candidate) => candidate.id === id)
  const wave = batch ? nextWave(batch) : null
  if (!batch || wave === null) {
    return
  }
  const waves = wavesOf(batch.tasks)
  const started: string[] = []
  for (const [index, task] of batch.tasks.entries()) {
    if (waves[index] === wave && !task.started) {
      if (!queueTaskDraft(draftOf(batch, task))) {
        break
      }
      started.push(task.id)
    }
  }
  changeBatch(id, (current) => current.tasks.forEach((task) => (task.started ||= started.includes(task.id))))
  useHostStore.getState().setStatus(
    started.length > 0 ? `Vague ${wave} du lot « ${batch.title} » : ${started.length} tâche${started.length > 1 ? 's' : ''} dans la file, démarrées selon la limite d’agents.` : 'Aucune tâche de cette vague n’a pu entrer dans la file.',
    started.length > 0 ? StatusLevel.Info : StatusLevel.Error,
  )
}

export const removeBatch = (id: string): void => {
  useSessionStore.getState().change((session) => {
    session.batches = (session.batches ?? []).filter((batch) => batch.id !== id)
  })
  if (useBatchStore.getState().selected === id) {
    useBatchStore.getState().select(null)
  }
}
