export interface TurnFile {
  path: string
  status: string
  added: number
  removed: number
}

export interface AgentTurn {
  id: string
  pane: string
  number: number
  before: string
  after?: string
  startedAtUtc: string
  endedAtUtc?: string
  undone: boolean
  summary?: string
  files: TurnFile[]
}

export type TurnsHostMessage =
  | { type: 'turns.listed'; request: number; turns: AgentTurn[] }
  | { type: 'turns.failed'; request: number; message: string }
  | { type: 'turns.changed'; path: string }

export type TurnsWebMessage =
  | { type: 'turns.begin'; path: string; pane: string }
  | { type: 'turns.end'; path: string; pane: string; body: string }
  | { type: 'turns.list'; request: number; path: string }
  | { type: 'turns.undo'; request: number; path: string; id: string }
  | { type: 'turns.redo'; request: number; path: string; id: string }
