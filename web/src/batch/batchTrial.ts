import { askAtelier, typeToClaude } from '../atelier/missionActions'
import { isChatPane, markChatPane, startProfileChat } from '../chat/chatActions'
import { ChatProfile } from '../model/chatProfile'
import { useAgentStore } from '../store/agentStore'
import { bridge } from '../bridge/bridge'
import type { BatchTrialReply } from '../bridge/atelierMessages'
import type { HostMessageOf } from '../bridge/messages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { WorktreeBranchMode, WorktreeOperation } from '../bridge/worktreeMessages'
import { batchGroupId, placeInBatchGroup } from '../model/batches'
import { MIN_TRIAL_BRANCHES, trialBranchOf, trialBranches, trialPrompt, trialSummary } from '../model/batchTrial'
import { activePane, createWorkspace, DEFAULT_SHELL, panesOf, type Batch, type BatchTrial } from '../model/session'
import type { TaskEntry } from '../model/tasks'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { askHost } from '../task/taskActions'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { queueWorktreeTask } from '../worktree/worktreeActions'

const TRIAL_TIMEOUT_MS = 5 * 60 * 1000
const CREATION_TIMEOUT_MS = 590_000
const TOO_FEW = `Il faut au moins ${MIN_TRIAL_BRANCHES} tâches prêtes et non fusionnées pour essayer le lot ensemble.`
const NO_BASE = 'Tily ne connaît pas la branche de base du dépôt : choisissez-la dans les réglages des worktrees.'

type Created = HostMessageOf<'worktrees.created'>
type Failed = HostMessageOf<'worktrees.failed'>

const running = new Set<string>()

const batchOf = (id: string): Batch | undefined => useSessionStore.getState().session?.batches?.find((candidate) => candidate.id === id)

const setStatus = (message: string, level = StatusLevel.Info) => useHostStore.getState().setStatus(message, level)

const changeTrial = (batchId: string, change: (trial: BatchTrial) => void): void =>
  useSessionStore.getState().change((session) => {
    const trial = session.batches?.find((candidate) => candidate.id === batchId)?.trial
    if (trial) {
      change(trial)
    }
  })

const trialPane = (trial: BatchTrial | undefined): string | undefined => {
  const workspace = trial?.workspace ? useSessionStore.getState().session?.workspaces.find((candidate) => candidate.id === trial.workspace) : undefined
  return workspace ? panesOf(workspace.tabs[0].tree)[0]?.id : undefined
}

export const trialWorkspaceOf = (batch: Batch): string | undefined => (trialPane(batch.trial) ? batch.trial?.workspace : undefined)

const openTrialWorkspace = (batch: Batch, path: string, trial: Omit<BatchTrial, 'workspace' | 'results'> & Partial<BatchTrial>): void => {
  const created = createWorkspace(`Essai · ${batch.title}`, path, DEFAULT_SHELL)
  const pane = { ...activePane(created.tabs[0]), chat: ChatProfile.Trial }
  const tab = { ...created.tabs[0], tree: { pane } }
  const workspace = { ...created, tabs: [tab] }
  useSessionStore.getState().change((session) => {
    placeInBatchGroup(session, workspace, batchGroupId(batch))
    const current = session.batches?.find((candidate) => candidate.id === batch.id)
    if (current) {
      current.trial = { results: [], ...trial, path, workspace: workspace.id }
    }
  })
  panesOf(tab.tree).forEach((pane) => terminalRegistry.startDetached(pane))
}

const deliverTrialPrompt = (paneId: string, prompt: string): void => {
  const pane = useSessionStore.getState().session?.workspaces.flatMap((workspace) => workspace.tabs.flatMap((tab) => panesOf(tab.tree))).find((candidate) => candidate.id === paneId)
  if (!pane) {
    return
  }
  if (isChatPane(paneId) || useAgentStore.getState().agents[paneId]) {
    typeToClaude(paneId, prompt)
    return
  }
  markChatPane(paneId, ChatProfile.Trial)
  startProfileChat({ ...pane, chat: ChatProfile.Trial }, prompt, pane.claudeSession)
}

const runTrial = async (batchId: string, branches: string[]): Promise<void> => {
  const trial = batchOf(batchId)?.trial
  if (!trial) {
    return
  }
  setStatus(`Essai du lot : fusion de ${branches.length} branches dans le worktree d’essai…`)
  const { trial: ran } = await askAtelier<{ trial: BatchTrialReply }>(
    'atelier.trialRan',
    (request) => bridge.send({ type: 'atelier.trial', request, path: trial.path, branch: trial.branch, base: trial.base, branches }),
    TRIAL_TIMEOUT_MS,
  )
  const results = ran.branches.map((result) => ({ branch: result.branch, outcome: result.outcome, files: result.files, ...(result.message ? { message: result.message } : {}) }))
  changeTrial(batchId, (current) => {
    current.results = results
    current.ranAtUtc = new Date().toISOString()
  })
  const batch = batchOf(batchId)
  const pane = trialPane(batch?.trial)
  if (!batch || !pane) {
    return
  }
  setStatus(`Essai du lot « ${batch.title} » : ${trialSummary(results)}. Claude construit et teste l’ensemble dans « Essai · ${batch.title} ».`)
  deliverTrialPrompt(pane, trialPrompt(batch, trial.base, results))
}

const createTrial = async (batch: Batch): Promise<void> => {
  const branch = trialBranchOf(batch)
  const { plan } = await askHost<HostMessageOf<'worktrees.planned'>>('worktrees.planned', (request) =>
    bridge.send({ type: 'worktrees.plan', request, repository: batch.repository, branch, mode: WorktreeBranchMode.New, project: batch.project }),
  )
  if (plan.error || !plan.path) {
    throw new Error(plan.error ?? 'Tily n’a pas pu déterminer le dossier du worktree d’essai.')
  }
  const base = plan.defaultBase
  if (!base) {
    throw new Error(NO_BASE)
  }
  await new Promise<void>((resolve, reject) => {
    const request = newAgentRequest()
    let created = false
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Le worktree d’essai n’a pas été créé à temps.'))
    }, CREATION_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type === 'worktrees.created') {
        const done = message as Created
        created = true
        openTrialWorkspace(batch, done.path, { path: done.path, branch: done.branch, base })
        return
      }
      if (type === 'worktrees.done' || type === 'worktrees.failed') {
        clearTimeout(timer)
        stop()
        if (type === 'worktrees.failed' || !created) {
          reject(new Error(type === 'worktrees.failed' ? (message as Failed).message : 'Le worktree d’essai n’a pas été créé.'))
        } else {
          resolve()
        }
      }
    })
    queueWorktreeTask({ request, operation: WorktreeOperation.Create, fromDialog: false }, `Création du worktree d’essai du lot « ${batch.title} »`)
    bridge.send({ type: 'worktrees.create', request, repository: batch.repository, branch, mode: WorktreeBranchMode.New, install: false, claude: false, database: true, project: batch.project, remember: false, rememberFolder: false })
  })
}

export const tryBatchTogether = async (batchId: string, entries: TaskEntry[]): Promise<void> => {
  const batch = batchOf(batchId)
  if (!batch || running.has(batchId)) {
    return
  }
  const branches = trialBranches(batch, entries)
  if (branches.length < MIN_TRIAL_BRANCHES) {
    setStatus(TOO_FEW, StatusLevel.Error)
    return
  }
  running.add(batchId)
  try {
    if (!batch.trial) {
      await createTrial(batch)
    } else if (!trialPane(batch.trial)) {
      openTrialWorkspace(batch, batch.trial.path, batch.trial)
    }
    await runTrial(batchId, branches)
  } catch (error) {
    setStatus(`Essai du lot « ${batch.title} » non lancé : ${(error as Error).message}`, StatusLevel.Error)
  } finally {
    running.delete(batchId)
  }
}
