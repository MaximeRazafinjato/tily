import { create } from 'zustand'
import { typeToClaude } from '../atelier/missionActions'
import { bridge } from '../bridge/bridge'
import { AgentState } from '../bridge/messages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import type { AgentTurn } from '../bridge/turnsMessages'
import { panesOf } from '../model/session'
import { REVIEWER_LABEL } from '../model/tasks'
import { useAgentStore } from '../store/agentStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'

const REPLY_TIMEOUT_MS = 30_000

interface TurnsState {
  byPath: Record<string, AgentTurn[]>
  setTurns: (path: string, turns: AgentTurn[]) => void
}

export const useTurnsStore = create<TurnsState>()((set) => ({
  byPath: {},
  setTurns: (path, turns) => set((state) => ({ byPath: { ...state.byPath, [path]: turns } })),
}))

const openTurns = new Set<string>()

const taskPanes = () =>
  (useSessionStore.getState().session?.workspaces ?? [])
    .filter((workspace) => workspace.task)
    .flatMap((workspace) => workspace.tabs.flatMap((tab) => panesOf(tab.tree)))
    .filter((pane) => pane.label !== REVIEWER_LABEL)

export const trackAgentTurns = (): (() => void) =>
  useAgentStore.subscribe((state, previous) => {
    if (state.agents === previous.agents) {
      return
    }
    for (const pane of taskPanes()) {
      const now = state.agents[pane.id]
      const before = previous.agents[pane.id]
      if (now?.state === AgentState.Working && before?.state !== AgentState.Working && !openTurns.has(pane.id)) {
        openTurns.add(pane.id)
        bridge.send({ type: 'turns.begin', path: pane.path, pane: pane.id })
      } else if (openTurns.has(pane.id) && (!now || now.state === AgentState.Done || now.state === AgentState.Error)) {
        openTurns.delete(pane.id)
        bridge.send({ type: 'turns.end', path: pane.path, pane: pane.id, body: now?.detail ?? '' })
      }
    }
  })

const askTurns = (send: (request: number) => void): Promise<AgentTurn[]> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas répondu à temps pour les tours.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type !== 'turns.listed' && type !== 'turns.failed') {
        return
      }
      clearTimeout(timer)
      stop()
      if (type === 'turns.failed') {
        reject(new Error((message as { message: string }).message))
      } else {
        resolve((message as { turns: AgentTurn[] }).turns)
      }
    })
    send(request)
  })

const keep = (path: string, run: (request: number) => void): Promise<boolean> =>
  askTurns(run).then(
    (turns) => {
      useTurnsStore.getState().setTurns(path, turns)
      return true
    },
    (error: Error) => {
      useHostStore.getState().setStatus(error.message, StatusLevel.Error)
      return false
    },
  )

export const loadTurns = (path: string): Promise<boolean> => keep(path, (request) => bridge.send({ type: 'turns.list', request, path }))

export const receiveTurnsChanged = (path: string): void => {
  if (useTurnsStore.getState().byPath[path] !== undefined) {
    void loadTurns(path)
  }
}

export const undoTurn = async (path: string, turn: AgentTurn, notifyPane: string | null): Promise<void> => {
  if (await keep(path, (request) => bridge.send({ type: 'turns.undo', request, path, id: turn.id }))) {
    useHostStore.getState().setStatus(`Tour ${turn.number} annulé : ${turn.files.length} fichier(s) revenu(s) à leur état d’avant.`)
    if (notifyPane) {
      typeToClaude(notifyPane, `J’ai annulé ton tour ${turn.number} : ${turn.files.map((file) => file.path).join(', ')} sont revenus à leur état d’avant ce tour. Tiens-en compte pour la suite.`)
    }
  }
}

export const redoTurn = async (path: string, turn: AgentTurn): Promise<void> => {
  if (await keep(path, (request) => bridge.send({ type: 'turns.redo', request, path, id: turn.id }))) {
    useHostStore.getState().setStatus(`Tour ${turn.number} rétabli.`)
  }
}
