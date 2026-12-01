import type { MissionAutonomy, MissionKind } from '../model/session'

export type AtelierHostMessage =
  | { type: 'atelier.created'; request: number; folder: string; name: string; command: string; prompt: string }
  | { type: 'atelier.agentCreated'; request: number; folder: string; name: string; command: string; prompt: string }
  | { type: 'atelier.rooted'; request: number; root: string; trusted: boolean }
  | { type: 'atelier.trusted'; request: number; root: string }
  | { type: 'atelier.failed'; request: number; message: string }
  | { type: 'atelier.resumed'; request: number; command: string; prompt: string | null }

export type AtelierWebMessage =
  | { type: 'atelier.create'; request: number; title: string; body: string; kind: MissionKind; mode: MissionAutonomy }
  | { type: 'atelier.agent'; request: number; path: string; title: string; name: string; body: string; mode: MissionAutonomy }
  | { type: 'atelier.journal'; path: string; message: string }
  | { type: 'atelier.root'; request: number }
  | { type: 'atelier.trust'; request: number }
  | { type: 'atelier.resume'; request: number; path: string; title: string; body: string; mode: MissionAutonomy; id?: string; kind: string }
