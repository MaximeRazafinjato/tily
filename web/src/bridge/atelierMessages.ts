import type { MissionAutonomy, MissionKind } from '../model/session'

export type AtelierHostMessage =
  | { type: 'atelier.created'; request: number; folder: string; name: string; command: string; prompt: string }
  | { type: 'atelier.agentCreated'; request: number; folder: string; name: string; command: string; prompt: string }
  | { type: 'atelier.rooted'; request: number; root: string }
  | { type: 'atelier.failed'; request: number; message: string }

export type AtelierWebMessage =
  | { type: 'atelier.create'; request: number; title: string; body: string; kind: MissionKind; mode: MissionAutonomy }
  | { type: 'atelier.agent'; request: number; path: string; title: string; name: string; body: string; mode: MissionAutonomy }
  | { type: 'atelier.journal'; path: string; message: string }
  | { type: 'atelier.root'; request: number }
