export enum ChatEventKind {
  Started = 'started',
  Text = 'text',
  TextDelta = 'textDelta',
  Tool = 'tool',
  ToolResult = 'toolResult',
  Permission = 'permission',
  Question = 'question',
  Plan = 'plan',
  Finished = 'finished',
  Interrupted = 'interrupted',
  UserText = 'userText',
}

export interface ChatQuestionOption {
  label: string
  description?: string
}

export interface ChatQuestion {
  question: string
  header?: string
  options: ChatQuestionOption[]
  multiSelect?: boolean
}

export interface ChatEvent {
  kind: ChatEventKind
  sessionId?: string | null
  text?: string | null
  toolId?: string | null
  toolName?: string | null
  summary?: string | null
  requestId?: string | null
  isError?: boolean
  subagent?: boolean
  input?: unknown
}

export type ChatHostMessage =
  | { type: 'chat.event'; pane: string; event: ChatEvent }
  | { type: 'chat.exited'; pane: string; code: number }
  | { type: 'chat.failed'; pane: string; message: string }
  | { type: 'chat.history'; pane: string; id: string | null; events: ChatEvent[] }

export type ChatWebMessage =
  | { type: 'chat.start'; pane: string; path: string; mode: string; id?: string; body?: string; kind?: string }
  | { type: 'chat.send'; pane: string; body: string }
  | { type: 'chat.allow'; pane: string; id: string; data: string }
  | { type: 'chat.deny'; pane: string; id: string; body: string }
  | { type: 'chat.answer'; pane: string; id: string; data: string }
  | { type: 'chat.interrupt'; pane: string }
  | { type: 'chat.stop'; pane: string }
  | { type: 'chat.history'; pane: string; id: string }
