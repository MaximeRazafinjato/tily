import { bridge } from '../bridge/bridge'
import type { ChatEvent } from '../bridge/chatMessages'
import type { ChatProfile } from '../model/chatProfile'
import { MissionAutonomy, panesOf, type Pane, type WorkspaceTask } from '../model/session'
import { joinPane } from '../terminal/terminalActions'
import { withTilyServer } from '../claude/claudeCli'
import { useSessionStore } from '../store/sessionStore'
import { appendChatEntry, applyChatEvent, ChatDecision, ChatEntryKind, EMPTY_CONVERSATION, entry, useChatStore, type ChatEntry } from './chatStore'

const PERMISSION_MODES: Record<MissionAutonomy, string> = {
  [MissionAutonomy.All]: 'bypassPermissions',
  [MissionAutonomy.Edits]: 'acceptEdits',
  [MissionAutonomy.Ask]: 'default',
}

const PLAN_MODE = 'plan'

export const permissionModeOf = (autonomy: MissionAutonomy, planFirst: boolean): string => (planFirst ? PLAN_MODE : PERMISSION_MODES[autonomy])

const update = useChatStore.getState().update

const rememberSession = (pane: string, sessionId: string): void => {
  const known = useSessionStore.getState().session?.workspaces.some((workspace) =>
    workspace.tabs.some((tab) => panesOf(tab.tree).some((item) => item.id === pane && item.claudeSession === sessionId && (!workspace.task || workspace.task.conversation === sessionId))),
  )
  if (known) {
    return
  }
  useSessionStore.getState().change((session) => {
    for (const workspace of session.workspaces) {
      const item = workspace.tabs.flatMap((tab) => panesOf(tab.tree)).find((candidate) => candidate.id === pane)
      if (!item) {
        continue
      }
      item.claudeSession = sessionId
      if (workspace.task) {
        workspace.task.conversation = sessionId
      }
    }
  })
}

export const startChat = (pane: string, path: string, mode: string, firstMessage?: string, resumeSession?: string, profile?: ChatProfile): void => {
  update(pane, (conversation) => ({
    ...(firstMessage ? appendChatEntry(conversation, entry({ kind: ChatEntryKind.User, text: firstMessage })) : conversation),
    running: true,
    working: Boolean(firstMessage),
    error: null,
  }))
  bridge.send({ type: 'chat.start', pane, path, mode, ...(resumeSession ? { id: resumeSession } : {}), ...(firstMessage ? { body: firstMessage } : {}), ...(profile ? { kind: profile } : {}) })
}

export const startProfileChat = (pane: Pane, firstMessage?: string, resumeSession?: string): void =>
  startChat(pane.id, pane.path, PERMISSION_MODES[MissionAutonomy.Ask], firstMessage, resumeSession, pane.chat)

export const markChatPane = (paneId: string, profile: ChatProfile | undefined): void =>
  useSessionStore.getState().change((session) => {
    const pane = session.workspaces.flatMap((workspace) => workspace.tabs.flatMap((tab) => panesOf(tab.tree))).find((candidate) => candidate.id === paneId)
    if (pane && pane.chat !== profile) {
      if (profile) {
        pane.chat = profile
      } else {
        delete pane.chat
      }
    }
  })

export const sendChat = (pane: string, text: string): void => {
  const body = text.trim()
  if (!body) {
    return
  }
  update(pane, (conversation) => ({ ...appendChatEntry(conversation, entry({ kind: ChatEntryKind.User, text: body })), working: true, error: null }))
  bridge.send({ type: 'chat.send', pane, body })
}

const decide = (pane: string, item: ChatEntry, decision: ChatDecision): void =>
  update(pane, (conversation) => ({ ...conversation, entries: conversation.entries.map((current) => (current.id === item.id ? { ...current, decision } : current)) }))

export const allowChatRequest = (pane: string, item: ChatEntry): void => {
  if (!item.requestId) {
    return
  }
  decide(pane, item, ChatDecision.Allowed)
  bridge.send({ type: 'chat.allow', pane, id: item.requestId, data: JSON.stringify(item.input ?? {}) })
}

export const denyChatRequest = (pane: string, item: ChatEntry, reason = ''): void => {
  if (!item.requestId) {
    return
  }
  decide(pane, item, ChatDecision.Denied)
  bridge.send({ type: 'chat.deny', pane, id: item.requestId, body: reason })
}

export const answerChatQuestion = (pane: string, item: ChatEntry, answers: Record<string, string>): void => {
  if (!item.requestId) {
    return
  }
  decide(pane, item, ChatDecision.Allowed)
  bridge.send({ type: 'chat.answer', pane, id: item.requestId, data: JSON.stringify({ input: item.input ?? {}, answers }) })
}

export const interruptChat = (pane: string): void => bridge.send({ type: 'chat.interrupt', pane })

export const stopChat = (pane: string): void => {
  update(pane, (conversation) => ({ ...conversation, running: false, working: false }))
  bridge.send({ type: 'chat.stop', pane })
}

export const receiveChatEvent = (pane: string, event: ChatEvent): void => {
  update(pane, (conversation) => applyChatEvent(conversation, event))
  if (event.sessionId) {
    rememberSession(pane, event.sessionId)
  }
}

export const receiveChatExited = (pane: string): void => update(pane, (conversation) => ({ ...conversation, running: false, working: false, streaming: '' }))

export const receiveChatFailed = (pane: string, message: string): void => update(pane, (conversation) => ({ ...conversation, working: false, error: message }))

export const isChatPane = (pane: string): boolean => useChatStore.getState().conversations[pane]?.running === true

export const sendToChatIfAny = (pane: string, text: string): boolean => {
  if (!isChatPane(pane)) {
    return false
  }
  sendChat(pane, text)
  return true
}

const requestedHistories = new Set<string>()

export const requestChatHistory = (pane: string, sessionId: string): void => {
  const conversation = useChatStore.getState().conversations[pane]
  const key = `${pane}:${sessionId}`
  if (conversation?.running || (conversation?.entries.length ?? 0) > 0 || requestedHistories.has(key)) {
    return
  }
  requestedHistories.add(key)
  bridge.send({ type: 'chat.history', pane, id: sessionId })
}

export const receiveChatHistory = (pane: string, sessionId: string | null, events: ChatEvent[]): void =>
  update(pane, (conversation) =>
    conversation.entries.length > 0 || events.length === 0
      ? conversation
      : { ...events.reduce(applyChatEvent, { ...conversation, streaming: '' }), running: conversation.running, working: conversation.working, streaming: '', sessionId: conversation.sessionId ?? sessionId },
  )

export const clearChat = (pane: string): void => update(pane, () => EMPTY_CONVERSATION)

export const stopMissingChats = (livePaneIds: Set<string>): void => {
  for (const [pane, conversation] of Object.entries(useChatStore.getState().conversations)) {
    if (!livePaneIds.has(pane) && conversation.running) {
      stopChat(pane)
    }
  }
}

export const chatSessionOf = (pane: string, saved: string | undefined): string | undefined => useChatStore.getState().conversations[pane]?.sessionId ?? saved

export const terminalCommandFor = (pane: string, saved: string | undefined, mode: string | undefined): string | undefined => {
  const sessionId = chatSessionOf(pane, saved)
  if (!sessionId) {
    return undefined
  }
  stopChat(pane)
  const permission = mode && mode !== PLAN_MODE ? ` --permission-mode ${mode}` : ''
  return withTilyServer(`claude${permission} --resume ${sessionId}`)
}

export const resumeChat = (pane: string, task: WorkspaceTask): void => {
  const sessionId = chatSessionOf(pane, task.conversation)
  if (sessionId) {
    startChat(pane, task.worktree ?? task.repository, task.chatMode ?? 'default', undefined, sessionId)
  }
}

export const openChatInTerminal = (pane: string, task: WorkspaceTask): void => {
  const command = terminalCommandFor(pane, task.conversation, undefined)
  if (command) {
    bridge.send({ type: 'terminal.input', pane, data: `${command}\r` })
    joinPane(pane)
  }
}
