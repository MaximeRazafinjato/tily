import { markOnboarding, OnboardingStep } from '../onboarding/onboardingActions'
import { bridge } from '../bridge/bridge'
import type { HostMessageOf } from '../bridge/messages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { WorktreeBranchMode, WorktreeOperation } from '../bridge/worktreeMessages'
import { typeToClaude } from '../atelier/missionActions'
import { awaitReadyClaude } from '../claude/claudeLaunch'
import { activePane, activeTab, activeWorkspace, createBrowserPane, createPane, createTab, createWorkspace, DEFAULT_SHELL, findPane, MissionAutonomy, panesOf, splitLeaf, SplitAxis, tabOfPane, type Tab, type WorkspaceTask } from '../model/session'
import { loadBypassPrompt, skipBypassPromptIfAsked } from '../claude/bypassPrompt'
import { openMergeRequestForm } from '../forge/mergeRequestFormActions'
import { useTurnsStore } from './agentTurns'
import { loadTeamConfig, type TeamConfigRead } from './teamConfig'
import { placeInBatchGroup } from '../model/batches'
import { clampText, taskBranch, taskMergeRequestDescription, TASK_BRIEF_MAX, TASK_TITLE_MAX, taskPrompt } from '../model/tasks'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { TaskSource, useTaskStore, type TaskDraft } from '../store/taskStore'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { queueWorktreeTask } from '../worktree/worktreeActions'
import { agentSlotsFull, forgetTaskLaunch, noteTaskLaunch, queueTaskDraft } from './taskQueue'

const REPLY_TIMEOUT_MS = 15_000
const CREATION_TIMEOUT_MS = 590_000
const BRIEF_TIMEOUT_MS = 15 * 60 * 1000
const PLAN_MODE = ' --permission-mode plan'
const TASK_PERMISSION_FLAGS: Record<MissionAutonomy, string> = {
  [MissionAutonomy.All]: ' --permission-mode bypassPermissions',
  [MissionAutonomy.Edits]: ' --permission-mode acceptEdits',
  [MissionAutonomy.Ask]: '',
}
const NO_PANE = 'Aucun pane actif : ouvrez un terminal dans le dépôt de la tâche.'
const MISSING_FIELDS = 'Donnez un titre, un brief et une branche à la tâche.'
const BRIEF_NOT_DELIVERED = 'Claude n’a pas signalé qu’il était prêt : le brief de la tâche est copié dans le presse-papiers.'

type Created = HostMessageOf<'worktrees.created'>
type Failed = HostMessageOf<'worktrees.failed'>

export const askHost = <T>(type: string, send: (request: number) => void): Promise<T> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas obtenu de réponse de Git à temps.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (replyType, message) => {
      if (replyType === type) {
        clearTimeout(timer)
        stop()
        resolve(message as T)
      }
    })
    send(request)
  })

const activeFolder = (): string | undefined => {
  const { session } = useSessionStore.getState()
  const workspace = session ? activeWorkspace(session) : undefined
  return workspace ? activePane(activeTab(workspace)).path : undefined
}

export const repositoryOf = (folder: string): Promise<{ repository: string; project: string }> =>
  askHost<HostMessageOf<'worktrees.sourcesFound'>>('worktrees.sourcesFound', (request) => bridge.send({ type: 'worktrees.sources', request, path: folder })).then(({ sources }) => ({
    repository: sources.selected ?? sources.project,
    project: sources.project,
  }))

export const activeTaskFolder = (): string | undefined => activeFolder()

export const openNewTask = (source = TaskSource.Text): void => {
  const folder = activeFolder()
  if (!folder) {
    useHostStore.getState().setStatus(NO_PANE)
    return
  }
  bridge.send({ type: 'settings.get' })
  useTaskStore.getState().openDraft({ title: '', brief: '', branch: '', branchEdited: false, repository: '', project: '', base: '', planFirst: false, autonomy: MissionAutonomy.All, skipBypassPrompt: false, install: true, database: true, source, issue: null, template: null })
  loadBypassPrompt()
  void repositoryOf(folder)
    .then(async (found) => {
      useTaskStore.getState().changeDraft(found)
      applyTeamConfig(await loadTeamConfig(found.repository))
    })
    .catch((error: Error) => useTaskStore.getState().setError(error.message))
}

const applyTeamConfig = (team: TeamConfigRead): void => {
  const { draft, changeDraft, setError } = useTaskStore.getState()
  if (!draft) {
    return
  }
  const { tasks } = team.config
  changeDraft({
    team,
    base: draft.base || tasks.base || '',
    planFirst: tasks.planFirst ?? draft.planFirst,
    database: team.config.worktrees.replicateDatabase ?? draft.database,
    ...(draft.branchEdited || !draft.title ? {} : { branch: taskBranch(tasks.branch, draft.title, draft.issue) }),
  })
  if (team.error) {
    setError(team.error)
  }
}

export const trustTeamCommands = async (): Promise<void> => {
  const { draft, changeDraft, setError } = useTaskStore.getState()
  if (!draft?.repository) {
    return
  }
  try {
    changeDraft({ team: await loadTeamConfig(draft.repository, draft.team?.commands ?? []) })
  } catch (error) {
    setError((error as Error).message)
  }
}

export const changeTaskDraft = (patch: Partial<TaskDraft>): void => {
  const { draft, changeDraft } = useTaskStore.getState()
  if (!draft) {
    return
  }
  const branch = patch.title !== undefined && !draft.branchEdited ? { branch: taskBranch(draft.team?.config.tasks.branch, patch.title, draft.issue) } : {}
  changeDraft({ ...patch, ...branch, ...(patch.branch !== undefined ? { branchEdited: true } : {}) })
}

export const closeNewTask = (): void => useTaskStore.getState().closeDraft()

const deliverBrief = async (paneId: string, title: string, brief: string, planFirst: boolean): Promise<void> => {
  const ready = await awaitReadyClaude(paneId, BRIEF_TIMEOUT_MS)
  const prompt = taskPrompt(title, brief, planFirst)
  if (ready && typeToClaude(paneId, prompt)) {
    useHostStore.getState().setStatus(`Brief remis à Claude pour la tâche « ${title} ».`)
  } else {
    void navigator.clipboard.writeText(prompt).catch(() => undefined)
    useHostStore.getState().setStatus(BRIEF_NOT_DELIVERED, StatusLevel.Error)
  }
}

const openTaskWorkspace = (created: Created, draft: TaskDraft, focus: boolean): void => {
  const workspace = createWorkspace(draft.title.trim(), created.path, DEFAULT_SHELL)
  const task: WorkspaceTask = {
    id: workspace.id,
    title: clampText(draft.title.trim(), TASK_TITLE_MAX),
    brief: clampText(draft.brief.trim(), TASK_BRIEF_MAX),
    branch: created.branch,
    repository: draft.repository,
    worktree: created.path,
    planFirst: draft.planFirst,
    ...(draft.issue ? { issue: draft.issue } : {}),
    createdAtUtc: new Date().toISOString(),
  }
  const tab = workspace.tabs[0]
  const pane = activePane(tab)
  terminalRegistry.runAtStart(pane.id, `${created.claude ?? 'claude'}${draft.planFirst ? PLAN_MODE : TASK_PERMISSION_FLAGS[draft.autonomy]}`)
  const startupTabs = startupTabsOf(draft, created.path)
  workspace.tabs.push(...startupTabs.map(({ tab }) => tab))
  const install = installCommandOf(draft, created.install)
  if (install) {
    const installPane = createPane(created.path, DEFAULT_SHELL)
    tab.tree = splitLeaf(tab.tree, pane.id, SplitAxis.Vertical, installPane)
    terminalRegistry.runAtStart(installPane.id, install)
  }
  useSessionStore.getState().change((session) => {
    placeInBatchGroup(session, { ...workspace, task }, draft.group)
    if (focus) {
      session.active = workspace.id
    }
  })
  if (!focus) {
    panesOf(tab.tree).forEach((started) => terminalRegistry.startDetached(started))
  }
  startupTabs.forEach(({ tab: startup, command }) => {
    if (command) {
      const startupPane = activePane(startup)
      terminalRegistry.runAtStart(startupPane.id, command)
      terminalRegistry.startDetached(startupPane)
    }
  })
  void deliverBrief(pane.id, task.title, task.brief, task.planFirst)
  markOnboarding(OnboardingStep.Task)
}

const runTaskCreation = (draft: TaskDraft, focus: boolean, onFailed?: (message: string) => void): void => {
  const request = newAgentRequest()
  const timer = setTimeout(() => stop(), CREATION_TIMEOUT_MS)
  const stop = listenReplies(request, (type, message) => {
    if (type === 'worktrees.created') {
      openTaskWorkspace(message as Created, draft, focus)
      return
    }
    if (type === 'worktrees.done' || type === 'worktrees.failed') {
      clearTimeout(timer)
      stop()
      if (type === 'worktrees.failed' && onFailed) {
        onFailed((message as Failed).message)
      } else if (type === 'worktrees.failed') {
        useHostStore.getState().setStatus(`Tâche « ${draft.title} » non créée : ${(message as Failed).message}`, StatusLevel.Error)
      }
    }
  })
  queueWorktreeTask({ request, operation: WorktreeOperation.Create, fromDialog: false }, `Création de la tâche « ${draft.title} »`)
  bridge.send({ type: 'worktrees.create', request, repository: draft.repository, branch: draft.branch, mode: WorktreeBranchMode.New, base: draft.base || undefined, install: draft.install, claude: true, database: draft.database, project: draft.project, remember: false, rememberFolder: false })
}

const planError = async (draft: TaskDraft): Promise<string | null> => {
  const { plan } = await askHost<HostMessageOf<'worktrees.planned'>>('worktrees.planned', (request) =>
    bridge.send({ type: 'worktrees.plan', request, repository: draft.repository, branch: draft.branch.trim(), mode: WorktreeBranchMode.New, base: draft.base || undefined, project: draft.project }),
  )
  return plan.error || !plan.path ? (plan.error ?? 'Tily n’a pas pu déterminer le dossier du worktree.') : null
}

const withTeam = async (draft: TaskDraft): Promise<TaskDraft> => (draft.team || !draft.repository ? draft : { ...draft, team: await loadTeamConfig(draft.repository).catch(() => null) })

const startupTabsOf = (draft: TaskDraft, path: string): { tab: Tab; command?: string }[] =>
  (draft.team?.config.startup.tabs ?? []).flatMap((startup) => {
    if (startup.url) {
      return [{ tab: { ...tabOfPane(createBrowserPane(path, DEFAULT_SHELL, startup.url)), name: startup.name, manual: true } }]
    }
    return startup.command && draft.team?.trusted ? [{ tab: { ...createTab(path, DEFAULT_SHELL), name: startup.name, manual: true }, command: startup.command }] : []
  })

export const installCommandOf = (draft: TaskDraft, detected: string | undefined): string | null => {
  const team = draft.team?.trusted ? draft.team.config.worktrees : null
  const install = draft.install ? (team?.install ?? detected) : undefined
  const commands = [install, ...(team?.afterCreate ?? [])].filter((command): command is string => Boolean(command))
  return commands.length > 0 ? commands.join(' ; ') : null
}

export const launchTask = async (draft: TaskDraft, focus: boolean, onFailed: (message: string) => void): Promise<string | null> => {
  const error = await planError(draft)
  if (!error) {
    runTaskCreation({ ...(await withTeam(draft)), branch: draft.branch.trim() }, focus, onFailed)
  }
  return error
}

const completeDraft = (): TaskDraft | null => {
  const { draft, setError } = useTaskStore.getState()
  if (draft && (!draft.title.trim() || !draft.brief.trim() || !draft.branch.trim() || !draft.repository)) {
    setError(MISSING_FIELDS)
    return null
  }
  return draft
}

const applyBypassChoice = async (draft: TaskDraft): Promise<boolean> => {
  try {
    await skipBypassPromptIfAsked(draft.skipBypassPrompt ?? false, draft.autonomy === MissionAutonomy.All && !draft.planFirst)
    return true
  } catch (error) {
    useTaskStore.getState().setError((error as Error).message)
    return false
  }
}

export const queueNewTask = async (): Promise<void> => {
  const draft = completeDraft()
  if (draft && (await applyBypassChoice(draft)) && queueTaskDraft(draft)) {
    useTaskStore.getState().closeDraft()
  }
}

export const startTask = async (): Promise<void> => {
  const draft = completeDraft()
  const { setError, setStarting, closeDraft } = useTaskStore.getState()
  if (!draft || !(await applyBypassChoice(draft))) {
    return
  }
  if (agentSlotsFull()) {
    if (queueTaskDraft(draft)) {
      closeDraft()
    }
    return
  }
  setStarting(true)
  try {
    const error = await planError(draft)
    if (error) {
      setError(error)
      return
    }
    closeDraft()
    const launch = noteTaskLaunch(draft.branch.trim())
    runTaskCreation({ ...(await withTeam(draft)), branch: draft.branch.trim() }, true, (message) => {
      forgetTaskLaunch(launch)
      useHostStore.getState().setStatus(`Tâche « ${draft.title} » non créée : ${message}`, StatusLevel.Error)
    })
  } catch (error) {
    setError((error as Error).message)
  }
}

const NOT_A_REPOSITORY = 'Le pane actif de ce workspace n’est pas dans un dépôt Git : une tâche suit une branche.'

export const adoptWorkspaceAsTask = (workspaceId: string): void => {
  const { session, change } = useSessionStore.getState()
  const workspace = session?.workspaces.find((candidate) => candidate.id === workspaceId)
  const pane = workspace ? activePane(activeTab(workspace)) : undefined
  const context = pane ? useHostStore.getState().contexts[pane.id] : undefined
  if (!workspace || !pane || !context?.isRepository || !context.branch) {
    useHostStore.getState().setStatus(NOT_A_REPOSITORY, StatusLevel.Error)
    return
  }
  const root = context.worktreeRoot ?? pane.path
  const task: WorkspaceTask = { id: workspace.id, title: workspace.name, brief: '', branch: context.branch, repository: root, worktree: root, planFirst: false, createdAtUtc: new Date().toISOString() }
  change((draft) => {
    const target = draft.workspaces.find((candidate) => candidate.id === workspaceId)
    if (target) {
      target.task = task
    }
  })
  useHostStore.getState().setStatus(`Le workspace « ${workspace.name} » est devenu une tâche sur ${context.branch}.`)
}

export const openTaskMergeRequestForm = async (path: string, task: WorkspaceTask): Promise<void> => {
  const team = await loadTeamConfig(task.repository).catch(() => null)
  const reviewers = team?.config.tasks.reviewers ?? []
  openMergeRequestForm(path, task.branch, undefined, {
    title: task.title,
    description: taskMergeRequestDescription(task.brief, useTurnsStore.getState().byPath[path] ?? [], task.issue),
    ...(reviewers.length > 0 ? { reviewers } : {}),
  })
}

export const workspacePaneOf = (workspaceId: string): string | undefined => {
  const { session } = useSessionStore.getState()
  const workspace = session?.workspaces.find((candidate) => candidate.id === workspaceId)
  return workspace ? activeTab(workspace).active : undefined
}

export const paneExists = (paneId: string): boolean => {
  const { session } = useSessionStore.getState()
  return session !== null && findPane(session, paneId) !== undefined
}
