import type { MissionAutonomy, MissionKind, TrialOutcome } from '../model/session'

export interface TaskTemplate {
  id: string
  title: string
  brief: string
  planFirst: boolean
  source: string
}

export interface BatchTrialReply {
  base: string
  head: string
  branches: { branch: string; outcome: TrialOutcome; files: string[]; message: string | null }[]
}

export type AtelierHostMessage =
  | { type: 'atelier.trialRan'; request: number; trial: BatchTrialReply }
  | { type: 'atelier.templates'; request: number; templates: TaskTemplate[] }
  | { type: 'atelier.plan'; request: number; steps: string[] | null }
  | { type: 'atelier.created'; request: number; folder: string; name: string; command: string; prompt: string }
  | { type: 'atelier.agentCreated'; request: number; folder: string; name: string; command: string; prompt: string }
  | { type: 'atelier.rooted'; request: number; root: string; trusted: boolean }
  | { type: 'atelier.trusted'; request: number; root: string }
  | { type: 'atelier.failed'; request: number; message: string }
  | { type: 'atelier.bypassPrompt'; request: number; skipped: boolean }
  | { type: 'atelier.bypassPromptSkipped'; request: number; skipped: boolean }
  | { type: 'atelier.due'; mission: string }
  | { type: 'atelier.claudeResumed'; request: number; command: string }
  | { type: 'atelier.reran'; request: number; command: string; prompt: string }
  | { type: 'atelier.resumed'; request: number; command: string; prompt: string | null; session: string | null }

export type AtelierWebMessage =
  | { type: 'atelier.templates'; request: number; path: string }
  | { type: 'atelier.plan'; request: number; pane: string }
  | { type: 'atelier.trial'; request: number; path: string; branch: string; base: string; branches: string[] }
  | { type: 'atelier.create'; request: number; title: string; body: string; kind: MissionKind; mode: MissionAutonomy }
  | { type: 'atelier.agent'; request: number; path: string; title: string; name: string; body: string; mode: MissionAutonomy }
  | { type: 'atelier.journal'; path: string; message: string }
  | { type: 'atelier.root'; request: number }
  | { type: 'atelier.trust'; request: number }
  | { type: 'atelier.bypassPrompt'; request: number }
  | { type: 'atelier.skipBypassPrompt'; request: number }
  | { type: 'atelier.claudeResume'; request: number; id: string }
  | { type: 'atelier.rerun'; request: number; path: string; title: string; body: string; scope: MissionKind; mode: MissionAutonomy; kind: string }
  | { type: 'atelier.resume'; request: number; path: string; title: string; body: string; scope: MissionKind; mode: MissionAutonomy; id?: string; kind: string }
