import { create } from 'zustand'
import { ChatEventKind, type ChatEvent, type ChatQuestion } from '../bridge/chatMessages'

export enum ChatEntryKind {
  User = 'user',
  Assistant = 'assistant',
  Tool = 'tool',
  Permission = 'permission',
  Question = 'question',
  Plan = 'plan',
  Notice = 'notice',
}

export enum ChatDecision {
  Pending = 'pending',
  Allowed = 'allowed',
  Denied = 'denied',
}

export interface ChatEntry {
  id: string
  kind: ChatEntryKind
  text?: string
  toolName?: string
  summary?: string
  result?: string
  isError?: boolean
  requestId?: string
  input?: unknown
  questions?: ChatQuestion[]
  decision?: ChatDecision
}

export interface Conversation {
  entries: ChatEntry[]
  streaming: string
  running: boolean
  working: boolean
  sessionId: string | null
  error: string | null
}

interface ChatState {
  conversations: Record<string, Conversation>
  update: (pane: string, change: (conversation: Conversation) => Conversation) => void
}

const MAX_ENTRIES = 500
let nextEntry = 0

export const EMPTY_CONVERSATION: Conversation = { entries: [], streaming: '', running: false, working: false, sessionId: null, error: null }

export const useChatStore = create<ChatState>()((set) => ({
  conversations: {},
  update: (pane, change) => set((state) => ({ conversations: { ...state.conversations, [pane]: change(state.conversations[pane] ?? EMPTY_CONVERSATION) } })),
}))

export const entry = (fields: Omit<ChatEntry, 'id'>): ChatEntry => {
  nextEntry += 1
  return { id: `e${nextEntry}`, ...fields }
}

const append = (conversation: Conversation, added: ChatEntry): Conversation => ({ ...conversation, entries: [...conversation.entries, added].slice(-MAX_ENTRIES) })

const questionsOf = (input: unknown): ChatQuestion[] => {
  const questions = (input as { questions?: ChatQuestion[] } | null)?.questions
  return Array.isArray(questions) ? questions : []
}

export const applyChatEvent = (conversation: Conversation, event: ChatEvent): Conversation => {
  switch (event.kind) {
    case ChatEventKind.Started:
      return { ...conversation, running: true, sessionId: event.sessionId ?? conversation.sessionId }
    case ChatEventKind.TextDelta:
      return { ...conversation, working: true, streaming: conversation.streaming + (event.text ?? '') }
    case ChatEventKind.Text:
      return event.subagent ? conversation : { ...append(conversation, entry({ kind: ChatEntryKind.Assistant, text: event.text ?? '' })), streaming: '' }
    case ChatEventKind.Tool:
      return event.subagent ? conversation : append(conversation, entry({ kind: ChatEntryKind.Tool, toolName: event.toolName ?? '', summary: event.summary ?? '', requestId: event.toolId ?? undefined }))
    case ChatEventKind.ToolResult:
      return {
        ...conversation,
        entries: conversation.entries.map((item) => (item.kind === ChatEntryKind.Tool && item.requestId === event.toolId ? { ...item, result: event.text ?? '', isError: event.isError } : item)),
      }
    case ChatEventKind.Permission:
      return append(conversation, entry({ kind: ChatEntryKind.Permission, toolName: event.toolName ?? '', summary: event.summary ?? '', text: event.text ?? undefined, requestId: event.requestId ?? undefined, input: event.input, decision: ChatDecision.Pending }))
    case ChatEventKind.Question:
      return append(conversation, entry({ kind: ChatEntryKind.Question, requestId: event.requestId ?? undefined, input: event.input, questions: questionsOf(event.input), decision: ChatDecision.Pending }))
    case ChatEventKind.Plan:
      return append(conversation, entry({ kind: ChatEntryKind.Plan, requestId: event.requestId ?? undefined, input: event.input, text: event.text ?? '', decision: ChatDecision.Pending }))
    case ChatEventKind.UserText:
      return append(conversation, entry({ kind: ChatEntryKind.User, text: event.text ?? '' }))
    case ChatEventKind.Interrupted:
      return append({ ...conversation, streaming: '' }, entry({ kind: ChatEntryKind.Notice, text: 'Interrompu.' }))
    case ChatEventKind.Finished:
      return { ...conversation, working: false, streaming: '', sessionId: event.sessionId ?? conversation.sessionId }
    default:
      return conversation
  }
}

export const appendChatEntry = append
