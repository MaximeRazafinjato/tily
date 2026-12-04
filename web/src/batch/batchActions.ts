import { create } from 'zustand'
import { textArgument, type McpArguments } from '../mcp/mcpArguments'
import { batchGroupId, batchTitleOf, parseProposal, plannerPrompt, wavesOf, withAddedTask, withEditedTask, withoutTask, type BatchTaskEdit } from '../model/batches'
import { activeWorkspace, MissionAutonomy, type Batch, type BatchTask } from '../model/session'
import { branchOfTitle } from '../model/tasks'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { TaskSource, type TaskDraft } from '../store/taskStore'
import { activeTaskFolder, repositoryOf } from '../task/taskActions'
import { queueTaskDraft } from '../task/taskQueue'
import { startBackgroundClaude } from '../terminal/backgroundClaude'
import { withTilyServer } from '../claude/claudeCli'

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

export const saveBatchTask = (batchId: string, taskId: string | null, edit: BatchTaskEdit): void =>
  changeBatch(batchId, (batch) => {
    batch.tasks = taskId === null ? withAddedTask(batch.tasks, newId(), edit) : withEditedTask(batch.tasks, taskId, edit)
  })

export const removeBatchTask = (batchId: string, taskId: string): void =>
  changeBatch(batchId, (batch) => {
    batch.tasks = withoutTask(batch.tasks, taskId)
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
  const planner = startBackgroundClaude(workspace.id, draft.repository, PLANNER_LABEL, withTilyServer(PLANNER_COMMAND), plannerPrompt(batch.title, batch.need))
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

const draftOf = (batch: Batch, task: BatchTask, base: string, group: string): TaskDraft => {
  const after = task.after.map((id) => batch.tasks.find((candidate) => candidate.id === id)?.title).filter(Boolean)
  const context = [`Tâche du lot « ${batch.title} ».`, ...(after.length > 0 ? [`Elle suit : ${after.map((title) => `« ${title} »`).join(', ')}.`] : [])].join(' ')
  return {
    title: task.title,
    brief: `${task.brief}\n\n${context}`,
    branch: branchOfTitle(task.title),
    branchEdited: true,
    repository: batch.repository,
    project: batch.project,
    base,
    planFirst: false,
    autonomy: batch.autonomy ?? MissionAutonomy.All,
    install: true,
    database: true,
    source: TaskSource.Text,
    issue: null,
    template: null,
    group,
  }
}

const startTasks = (batch: Batch, starts: { task: BatchTask; base: string }[]): number => {
  const group = batchGroupId(batch)
  const started: { id: string; branch: string }[] = []
  for (const { task, base } of starts) {
    const draft = draftOf(batch, task, base, group)
    if (!queueTaskDraft(draft)) {
      break
    }
    started.push({ id: task.id, branch: draft.branch })
  }
  changeBatch(batch.id, (current) =>
    current.tasks.forEach((task) => {
      const entry = started.find((candidate) => candidate.id === task.id)
      if (entry) {
        task.started = true
        task.branch = entry.branch
      }
    }),
  )
  return started.length
}

const batchOf = (id: string): Batch | undefined => useSessionStore.getState().session?.batches?.find((candidate) => candidate.id === id)

const plural = (count: number): string => (count > 1 ? `${count} tâches` : '1 tâche')

export const startBatchWave = (id: string): void => {
  const batch = batchOf(id)
  if (!batch) {
    return
  }
  const count = startTasks(
    batch,
    batch.tasks.filter((task) => task.after.length === 0 && !task.started).map((task) => ({ task, base: '' })),
  )
  useHostStore.getState().setStatus(
    count > 0 ? `Vague 1 du lot « ${batch.title} » : ${plural(count)} dans la file, démarrées selon la limite d’agents.` : 'Aucune tâche de la vague 1 n’a pu entrer dans la file.',
    count > 0 ? StatusLevel.Info : StatusLevel.Error,
  )
}

export const changeBatchAutonomy = (id: string, autonomy: MissionAutonomy): void =>
  changeBatch(id, (batch) => {
    batch.autonomy = autonomy
  })

export const changeBatchAutoContinue = (id: string, autoContinue: boolean): void =>
  changeBatch(id, (batch) => {
    batch.autoContinue = autoContinue
  })

export const startReadyBatchTasks = (id: string, ready: { taskId: string; base: string }[]): void => {
  const batch = batchOf(id)
  if (!batch) {
    return
  }
  const starts = ready.flatMap(({ taskId, base }) => {
    const task = batch.tasks.find((candidate) => candidate.id === taskId && !candidate.started)
    return task ? [{ task, base }] : []
  })
  const count = startTasks(batch, starts)
  if (count > 0) {
    useHostStore.getState().setStatus(`Lot « ${batch.title} » : ${plural(count)} prête${count > 1 ? 's' : ''} mise${count > 1 ? 's' : ''} dans la file.`)
  }
}

export const removeBatch = (id: string): void => {
  useSessionStore.getState().change((session) => {
    session.batches = (session.batches ?? []).filter((batch) => batch.id !== id)
  })
  if (useBatchStore.getState().selected === id) {
    useBatchStore.getState().select(null)
  }
}
