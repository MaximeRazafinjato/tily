import { create } from 'zustand'
import { bridge } from '../bridge/bridge'
import type { LineHistory } from '../bridge/lineHistoryMessages'
import type { HostMessageOf } from '../bridge/messages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { fileExtractPiece } from '../claude/claudeContext'
import { sendExtractToClaude } from '../claude/claudeSendActions'
import { goToCommitWhenReady } from '../git/commitSearch'
import { folderName } from '../model/session'
import { useHostStore } from '../store/hostStore'
import { usePreviewStore } from '../store/previewStore'
import { useSessionStore } from '../store/sessionStore'
import { lineAnchor } from './previewLines'

interface LineHistoryState {
  path: string | null
  line: number
  revision: string | null
  request: number | null
  history: LineHistory | null
  error: string | null
  show: (path: string, line: number, revision: string | null, request: number) => void
  receive: (request: number, history: LineHistory) => void
  fail: (request: number, error: string) => void
  close: () => void
}

export const useLineHistoryStore = create<LineHistoryState>()((set, get) => ({
  path: null,
  line: 0,
  revision: null,
  request: null,
  history: null,
  error: null,
  show: (path, line, revision, request) => set({ path, line, revision, request, history: null, error: null }),
  receive: (request, history) => {
    if (get().request === request) {
      set({ history })
    }
  },
  fail: (request, error) => {
    if (get().request === request) {
      set({ error })
    }
  },
  close: () => set({ path: null, request: null, history: null, error: null }),
}))

export const showLineHistory = (path: string, line: number, revision?: string): void => {
  const request = newAgentRequest()
  useLineHistoryStore.getState().show(path, line, revision ?? null, request)
  const stop = listenReplies(request, (type, message) => {
    if (type === 'lines.read') {
      useLineHistoryStore.getState().receive(request, (message as HostMessageOf<'lines.read'>).history)
    } else if (type === 'lines.failed') {
      useLineHistoryStore.getState().fail(request, (message as HostMessageOf<'lines.failed'>).message)
    } else {
      return
    }
    stop()
    if (usePreviewStore.getState().path === path) {
      usePreviewStore.getState().jumpTo(lineAnchor(line))
    }
  })
  bridge.send({ type: 'lines.history', request, path, line, ...(revision ? { commit: revision } : {}) })
}

export const closeLineHistory = (): void => useLineHistoryStore.getState().close()

export const openLineCommit = (sha: string): void => goToCommitWhenReady(sha)

export const taskOfBranches = (branches: string[]): string | null => {
  const tasks = (useSessionStore.getState().session?.workspaces ?? []).flatMap((workspace) => (workspace.task ? [workspace.task] : []))
  const taskBranches = new Set(tasks.map((task) => task.branch))
  if (branches.some((branch) => !taskBranches.has(branch))) {
    return null
  }
  const owners = tasks.filter((task) => branches.includes(task.branch)).sort((first, second) => first.createdAtUtc.localeCompare(second.createdAtUtc))
  return owners[0]?.title ?? null
}

export const sendLineToClaude = (path: string, line: number, text: string): void =>
  sendExtractToClaude(fileExtractPiece('', `${path}:${line}`, `${folderName(path)}:${line}`, text))

export const openLineInEditor = (path: string, line: number): void => {
  bridge.send({ type: 'files.openAt', path, line, column: 1 })
  useHostStore.getState().setStatus(`Ouverture dans l’éditeur : ${folderName(path)}:${line}`)
}
