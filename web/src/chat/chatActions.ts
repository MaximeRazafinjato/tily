import { bridge } from '../bridge/bridge'
import type { ChatEvent } from '../bridge/chatMessages'
import { MissionAutonomy, panesOf, type WorkspaceTask } from '../model/session'
import { joinPane } from '../terminal/terminalActions'
import { withTilyServer } from '../claude/claudeCli'
import { useSessionStore } from '../store/sessionStore'
import { appendChatEntry, applyChatEvent, ChatDecision, ChatEntryKind, entry, useChatStore, type ChatEntry } from './chatStore'

const PERMISSION_MODES: Record<MissionAutonomy, string> = {
  [MissionAutonomy.All]: 'bypassPermissions',
  [MissionAutonomy.Edits]: 'acceptEdits',
  [MissionAutonomy.Ask]: 'default',
}

export const permissionModeOf = (autonomy: MissionAutonomy, planFirst: boolean): string => (planFirst ? 'plan' : PERMISSION_MODES[autonomy])

const update = useChatStore.getState().update

const rememberSession = (pane: string, sessionId: string): void =>
  useSessionStore.getState().change((session) => {
    const workspace = session.workspaces.find((candidate) => candidate.tabs.some((tab) => panesOf(tab.tree).some((item) => item.id === pane)))
    if (workspace?.task && workspace.task.conversation !== sessionId) {
      workspace.task.conversation = sessionId
    }
  })

export const startChat = (pane: string, path: string, mode: string, firstMessage?: string, resumeSession?: string): void => {
  update(pane, (conversation) => ({
    ...(firstMessage ? appendChatEntry(conversation, entry({ kind: ChatEntryKind.User, text: firstMessage })) : conversation),
    running: true,
    working: Boolean(firstMessage),
    error: null,
  }))
  bridge.send({ type: 'chat.start', pane, path, mode, ...(resumeSession ? { id: resumeSession } : {}), ...(firstMessage ? { body: firstMessage } : {}) })
}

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

export const resumeChat = (pane: string, task: WorkspaceTask): void => {
  const sessionId = useChatStore.getState().conversations[pane]?.sessionId ?? task.conversation
  if (sessionId) {
    startChat(pane, task.worktree ?? task.repository, task.chatMode ?? 'default', undefined, sessionId)
  }
}

export const openChatInTerminal = (pane: string, task: WorkspaceTask): void => {
  const sessionId = useChatStore.getState().conversations[pane]?.sessionId ?? task.conversation
  if (!sessionId) {
    return
  }
  stopChat(pane)
  bridge.send({ type: 'terminal.input', pane, data: `${withTilyServer(`claude --resume ${sessionId}`)}\r` })
  joinPane(pane)
}
