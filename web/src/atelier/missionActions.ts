import type { Terminal } from '@xterm/xterm'
import { sendToChatIfAny } from '../chat/chatActions'
import { bridge } from '../bridge/bridge'
import type { HostMessageOf } from '../bridge/messages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { loadBypassPrompt, skipBypassPromptIfAsked } from '../claude/bypassPrompt'
import { awaitReadyClaude } from '../claude/claudeLaunch'
import { submitPrompt } from '../claude/claudeSendActions'
import { missionContaining, recurrenceOf } from '../model/missions'
import { markLaunching } from './missionLaunches'
import { activePane, activeTab, activeWorkspace, createWorkspace, DEFAULT_SHELL, MissionAutonomy, type Workspace, type WorkspaceMission } from '../model/session'
import { useAtelierStore, type MissionDraft } from '../store/atelierStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { terminalRegistry } from '../terminal/terminalRegistry'

const REPLY_TIMEOUT_MS = 15_000
const PROMPT_TIMEOUT_MS = 15 * 60 * 1000
const CHIEF_LABEL = 'Chef d’orchestre'
const MISSING_FIELDS = 'Donnez un titre et un objectif à la mission.'
const PROMPT_NOT_DELIVERED = 'Claude n’a pas signalé qu’il était prêt : sa consigne est copiée dans le presse-papiers.'
const ESCAPE = String.fromCharCode(27)
const PASTE_START = `${ESCAPE}[200~`
const PASTE_END = `${ESCAPE}[201~`
const CARRIAGE_RETURN = String.fromCharCode(13)
const LINE_BREAKS = /\r?\n/g

export const askAtelier = <T>(expected: string, send: (request: number) => void, timeoutMs = REPLY_TIMEOUT_MS): Promise<T> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas pu préparer le dossier à temps.'))
    }, timeoutMs)
    const stop = listenReplies(request, (type, message) => {
      if (type !== expected && type !== 'atelier.failed') {
        return
      }
      clearTimeout(timer)
      stop()
      if (type === 'atelier.failed') {
        reject(new Error((message as { message: string }).message))
      } else {
        resolve(message as T)
      }
    })
    send(request)
  })

export const missionsOf = (workspaces: Workspace[]): Workspace[] => workspaces.filter((workspace) => workspace.mission)

export const missionWorkspace = (missionId: string | null): Workspace | undefined =>
  missionId ? useSessionStore.getState().session?.workspaces.find((workspace) => workspace.id === missionId && workspace.mission) : undefined

const pasteInto = (terminal: Terminal, text: string): void => {
  if (terminal.element) {
    terminal.paste(text)
    return
  }
  const normalized = text.replace(LINE_BREAKS, CARRIAGE_RETURN)
  terminal.input(terminal.modes.bracketedPasteMode ? `${PASTE_START}${normalized}${PASTE_END}` : normalized, false)
}

export const typeToClaude = (paneId: string, text: string): boolean => {
  if (sendToChatIfAny(paneId, text)) {
    return true
  }
  const terminal = terminalRegistry.get(paneId)?.terminal
  if (!terminal) {
    return false
  }
  pasteInto(terminal, text)
  submitPrompt(terminal, document.activeElement?.closest('[data-pane-id]')?.getAttribute('data-pane-id') !== paneId)
  return true
}

const typedSafely = (paneId: string, text: string): boolean => {
  try {
    return typeToClaude(paneId, text)
  } catch {
    return false
  }
}

export const deliverPrompt = async (paneId: string, prompt: string, label: string, copyOnFailure = true): Promise<boolean> => {
  const ready = await awaitReadyClaude(paneId, PROMPT_TIMEOUT_MS)
  if (ready && typedSafely(paneId, prompt)) {
    useHostStore.getState().setStatus(`Consigne remise à « ${label} ».`)
    return true
  }
  if (copyOnFailure) {
    void navigator.clipboard.writeText(prompt).catch(() => undefined)
  }
  useHostStore.getState().setStatus(copyOnFailure ? PROMPT_NOT_DELIVERED : `« ${label} » n’a pas signalé qu’il était prêt : sa consigne est dans son AGENT.md.`, StatusLevel.Error)
  return false
}

export const openAtelierScreen = (): void => {
  const { session } = useSessionStore.getState()
  const current = session ? activeWorkspace(session) : undefined
  const store = useAtelierStore.getState()
  store.openScreen(current && !current.mission ? current.id : store.returnWorkspace)
  if (!missionWorkspace(store.missionId)) {
    store.selectMission(session ? (missionsOf(session.workspaces)[0]?.id ?? null) : null)
  }
}

export const closeAtelierScreen = (): void => {
  const { returnWorkspace, closeScreen } = useAtelierStore.getState()
  const { session, selectWorkspace } = useSessionStore.getState()
  closeScreen()
  const current = session ? activeWorkspace(session) : undefined
  if (!current?.mission) {
    return
  }
  const fallback = session?.workspaces.find((workspace) => workspace.id === returnWorkspace && !workspace.mission) ?? session?.workspaces.find((workspace) => !workspace.mission)
  if (fallback) {
    selectWorkspace(fallback.id)
  }
}

export const joinMissionPane = (paneId: string): boolean => {
  const mission = missionContaining(useSessionStore.getState().session?.workspaces ?? [], paneId)
  if (!mission) {
    return false
  }
  if (!useAtelierStore.getState().screenOpen) {
    openAtelierScreen()
  }
  useAtelierStore.getState().selectMission(mission.id)
  return true
}

export const toggleAtelierScreen = (): void => (useAtelierStore.getState().screenOpen ? closeAtelierScreen() : openAtelierScreen())

export const selectMission = (missionId: string): void => useAtelierStore.getState().selectMission(missionId)

export const openNewMission = (): void => {
  if (!useAtelierStore.getState().screenOpen) {
    openAtelierScreen()
  }
  useAtelierStore.getState().openDraft()
  bridge.send({ type: 'settings.get' })
  loadBypassPrompt()
  void askAtelier<HostMessageOf<'atelier.rooted'>>('atelier.rooted', (request) => bridge.send({ type: 'atelier.root', request }))
    .then((rooted) => useAtelierStore.getState().setRoot({ path: rooted.root, trusted: rooted.trusted }))
    .catch(() => useAtelierStore.getState().setRoot(null))
}

const trustRootIfAsked = async (draft: MissionDraft): Promise<void> => {
  const { root, setRoot } = useAtelierStore.getState()
  if (!root || root.trusted || !draft.trustRoot) {
    return
  }
  const trusted = await askAtelier<HostMessageOf<'atelier.trusted'>>('atelier.trusted', (request) => bridge.send({ type: 'atelier.trust', request }))
  setRoot({ path: trusted.root, trusted: true })
}

export const startMission = async (): Promise<void> => {
  const { draft, setError, setStarting, closeDraft, selectMission: choose } = useAtelierStore.getState()
  if (!draft) {
    return
  }
  if (!draft.title.trim() || !draft.objective.trim()) {
    setError(MISSING_FIELDS)
    return
  }
  setStarting(true)
  try {
    await trustRootIfAsked(draft)
    await skipBypassPromptIfAsked(draft.skipBypassPrompt, draft.autonomy === MissionAutonomy.All)
    const created = await askAtelier<HostMessageOf<'atelier.created'>>('atelier.created', (request) =>
      bridge.send({ type: 'atelier.create', request, title: draft.title, body: draft.objective, kind: draft.kind, mode: draft.autonomy }),
    )
    const workspace = createWorkspace(draft.title.trim(), created.folder, DEFAULT_SHELL)
    const createdAtUtc = new Date().toISOString()
    const mission: WorkspaceMission = { id: workspace.id, title: draft.title.trim(), objective: draft.objective.trim(), kind: draft.kind, autonomy: draft.autonomy, folder: created.folder, createdAtUtc, recurrence: recurrenceOf(draft.recurrence), lastRunUtc: createdAtUtc }
    const chief = { ...activePane(activeTab(workspace)), label: CHIEF_LABEL }
    const tab = { ...activeTab(workspace), name: CHIEF_LABEL, tree: { pane: chief } }
    useSessionStore.getState().change((session) => {
      session.workspaces.push({ ...workspace, tabs: [tab], mission })
    })
    closeDraft()
    choose(workspace.id)
    markLaunching(chief.id)
    terminalRegistry.runAtStart(chief.id, created.command)
    terminalRegistry.startDetached(chief)
    bridge.send({ type: 'atelier.journal', path: created.folder, message: 'Chef d’orchestre lancé.' })
    void deliverPrompt(chief.id, created.prompt, CHIEF_LABEL)
  } catch (error) {
    setError((error as Error).message)
  }
}
