import { bridge } from '../bridge/bridge'
import type { HostMessageOf } from '../bridge/messages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import type { SearchQuery } from '../bridge/searchMessages'
import { searchFileLabel } from './searchFiles'
import { sendExtractToClaude } from '../claude/claudeSendActions'
import { searchResultsPiece } from '../claude/claudeContext'
import { openPreviewAtLine } from '../preview/previewActions'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSearchStore } from '../store/searchStore'

const SEARCH_DELAY_MS = 250
const MAX_SENT_LINES = 200

let timer: number | undefined
let stopListening: (() => void) | null = null

const run = (folder: string): void => {
  const { pattern, matchCase, wholeWord, regex, allWorktrees, start } = useSearchStore.getState()
  stopListening?.()
  const request = newAgentRequest()
  start(request)
  stopListening = listenReplies(request, (type, message) => {
    if (type === 'search.results') {
      const { root, files, total, truncated } = message as HostMessageOf<'search.results'>
      useSearchStore.getState().receive(request, { root, files, total, truncated })
    } else if (type === 'search.failed') {
      useSearchStore.getState().fail(request, (message as HostMessageOf<'search.failed'>).message)
    } else {
      return
    }
    stopListening?.()
    stopListening = null
  })
  bridge.send({ type: 'search.run', request, path: folder, pattern, matchCase, wholeWord, regex, allWorktrees })
}

export const changeSearch = (folder: string, patch: Partial<SearchQuery>): void => {
  useSearchStore.getState().setQuery(patch)
  window.clearTimeout(timer)
  if (!useSearchStore.getState().pattern.trim()) {
    stopListening?.()
    stopListening = null
    useSearchStore.getState().clear()
    return
  }
  useSearchStore.setState({ running: true, error: null })
  timer = window.setTimeout(() => run(folder), SEARCH_DELAY_MS)
}

export const searchNow = (folder: string): void => {
  window.clearTimeout(timer)
  if (useSearchStore.getState().pattern.trim()) {
    run(folder)
  }
}

export const openSearchResult = (path: string, line: number): void => openPreviewAtLine(path, line)

export const openSearchResultInEditor = (path: string, line: number, column: number): void => {
  bridge.send({ type: 'files.openAt', path, line, column })
  useHostStore.getState().setStatus(`Ouverture dans l’éditeur : ${path}:${line}`)
}

export const sendSearchToClaude = (): void => {
  const { result, pattern } = useSearchStore.getState()
  if (!result || result.total === 0) {
    useHostStore.getState().setStatus('Aucun résultat à envoyer à Claude.', StatusLevel.Error)
    return
  }
  const lines = result.files.flatMap((file) => file.matches.map((match) => `${searchFileLabel(file)}:${match.line}: ${match.text}`)).slice(0, MAX_SENT_LINES)
  sendExtractToClaude(searchResultsPiece('', pattern, result.root, lines, result.total))
}
