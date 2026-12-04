import { markOnboarding, OnboardingStep } from '../onboarding/onboardingActions'
import { sendToConversation } from '../chat/chatRouting'
import type { Terminal } from '@xterm/xterm'
import { bridge } from '../bridge/bridge'
import { AgentState } from '../bridge/messages'
import type { ReviewMessage } from '../bridge/reviewMessages'
import { useReviewStore } from '../store/reviewStore'
import { activeTab, activeWorkspace, findPane, folderName } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { useClaudeSendStore } from '../store/claudeSendStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { commandTracking, finishedCommandOutput } from '../terminal/commandOutput'
import { focusPane, joinPane } from '../terminal/terminalActions'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { commandOutputPiece, commitPiece, composeForClaude, fileExtractPiece, filePiece, PieceKind, selectionPiece, terminalLinePiece, type ContextPiece } from './claudeContext'
import { claudeRecipients, type ClaudeRecipient } from './claudeRecipients'
import { openClaudeBeside } from './claudeLaunch'

const SUBMIT = '\r'
const FOCUS_IN = '\x1b[I'
const FOCUS_OUT = '\x1b[O'
const KEY_SPACING_MS = 80
const NOTHING_TO_SEND = 'Rien à envoyer : ajoutez un contexte ou un message.'
const NO_RECIPIENT = 'Aucun Claude Code choisi : lancez-en un (Leader puis C), puis renvoyez.'
const NOT_STARTED = 'Le terminal de ce Claude n’est pas démarré : affichez son onglet, puis réessayez.'
const SEND_CANCELLED = 'Envoi à Claude annulé.'
const NEW_CLAUDE_STARTING = 'Claude démarre à côté : le texte lui sera remis dès qu’il sera prêt.'
const NEW_CLAUDE_NOT_READY = 'Claude n’a pas signalé qu’il était prêt (hooks à installer dans Paramètres › Agents et MCP) : le texte est copié dans le presse-papiers.'

export const NEW_CLAUDE = 'new-claude'

let pieceCounter = 0
const nextPieceId = (): string => `piece-${++pieceCounter}`

const activePaneId = (): string | null => {
  const { session } = useSessionStore.getState()
  const workspace = session ? activeWorkspace(session) : undefined
  return workspace ? activeTab(workspace).active : null
}

const placeOf = (paneId: string): string => {
  const { session } = useSessionStore.getState()
  const pane = session ? findPane(session, paneId) : undefined
  return pane ? `« ${folderName(pane.path)} » (${pane.path})` : ''
}

const selectionOf = (paneId: string): ContextPiece | null => {
  const terminal = terminalRegistry.get(paneId)?.terminal
  const text = terminal?.hasSelection() ? terminal.getSelection() : ''
  return text.trim().length > 0 ? selectionPiece(nextPieceId(), text, placeOf(paneId)) : null
}

const lastFinishedCommand = (paneId: string) => {
  const terminal = terminalRegistry.get(paneId)?.terminal
  const last = terminal ? commandTracking(terminal).finished.at(-1) : undefined
  return terminal && last ? { terminal, last } : null
}

const lastOutputOf = (paneId: string): ContextPiece | null => {
  const finished = lastFinishedCommand(paneId)
  if (!finished) {
    return null
  }
  const output = finishedCommandOutput(finished.terminal, finished.last.id)
  return 'text' in output ? commandOutputPiece(nextPieceId(), finished.last.command, output.text, finished.last.success, placeOf(paneId)) : null
}

export const sendFinishedCommandToClaude = (paneId: string, commandId: number): boolean => {
  const terminal = terminalRegistry.get(paneId)?.terminal
  const finished = terminal ? commandTracking(terminal).finished.find((candidate) => candidate.id === commandId) : undefined
  const output = terminal && finished ? finishedCommandOutput(terminal, commandId) : null
  if (!finished || !output || !('text' in output)) {
    return false
  }
  openWithPieces(paneId, [commandOutputPiece(nextPieceId(), finished.command, output.text, finished.success, placeOf(paneId))])
  return true
}

const lastFailedOutputOf = (paneId: string): ContextPiece | null => (lastFinishedCommand(paneId)?.last.success === false ? lastOutputOf(paneId) : null)

const recipientsFor = (originPaneId: string | null): ClaudeRecipient[] => {
  const { session } = useSessionStore.getState()
  return session ? claudeRecipients(session, useAgentStore.getState().agents, originPaneId) : []
}

const openWithPieces = (paneId: string | null, pieces: ContextPiece[]): void =>
  useClaudeSendStore.getState().open({
    originPaneId: paneId,
    pieces,
    recipientId: recipientsFor(paneId)[0]?.paneId ?? (paneId ? NEW_CLAUDE : null),
    message: '',
  })

export const openSendToClaude = (paneId: string | null = activePaneId()): void => {
  const piece = paneId ? (selectionOf(paneId) ?? lastFailedOutputOf(paneId)) : null
  openWithPieces(paneId, piece ? [piece] : [])
}

export const sendPathToClaude = (path: string): void => openWithPieces(activePaneId(), [filePiece(nextPieceId(), path, folderName(path))])

export const sendExtractToClaude = (piece: Omit<ContextPiece, 'id'>): void => openWithPieces(activePaneId(), [{ ...piece, id: nextPieceId() }])

export const sendExtractToClaudeFrom = (paneId: string, piece: Omit<ContextPiece, 'id'>): void => openWithPieces(paneId, [{ ...piece, id: nextPieceId() }])

export const sendTerminalLineToClaude = (paneId: string, location: string, text: string): void =>
  openWithPieces(paneId, [terminalLinePiece(nextPieceId(), location, text)])

export const sendCommitToClaude = (sha: string, subject: string, author: string, root: string): void =>
  openWithPieces(activePaneId(), [commitPiece(nextPieceId(), sha, subject, author, root)])

export const sendPreviewToClaude = (path: string, name: string, container: HTMLElement | null): void => {
  const selection = window.getSelection()
  const text = selection && container && !selection.isCollapsed && container.contains(selection.anchorNode) ? selection.toString().trim() : ''
  openWithPieces(activePaneId(), [text ? fileExtractPiece(nextPieceId(), path, name, text) : filePiece(nextPieceId(), path, name)])
}

export const canAddLastOutput = (originPaneId: string | null, pieces: ContextPiece[]): boolean =>
  originPaneId !== null && !pieces.some((piece) => piece.kind === PieceKind.CommandOutput) && lastFinishedCommand(originPaneId) !== null

export const addLastOutput = (): void => {
  const { request, addPiece } = useClaudeSendStore.getState()
  const piece = request?.originPaneId ? lastOutputOf(request.originPaneId) : null
  if (piece) {
    addPiece(piece)
  } else {
    useHostStore.getState().setStatus('La sortie de la dernière commande n’est plus dans l’historique du terminal.', StatusLevel.Error)
  }
}

export const waitingRefusal = (recipient: ClaudeRecipient): string =>
  `Claude « ${recipient.tabName} » attend une réponse : répondez-lui dans son pane avant de lui envoyer autre chose.`

const REVIEW_SELECTOR = '[data-review]'

const reviewElement = (): HTMLElement | null => document.querySelector<HTMLElement>(REVIEW_SELECTOR)

const returnFocus = (originPaneId: string | null): void => {
  const review = reviewElement()
  if (review) {
    review.focus()
  } else if (originPaneId) {
    focusPane(originPaneId)
  }
}

const confirmReviewPieces = (pieces: ContextPiece[]): boolean => {
  const deliveries = pieces.flatMap((piece) => (piece.review ? [piece.review] : []))
  deliveries.forEach((delivery) => bridge.send({ type: 'review.sent', request: useReviewStore.getState().request, path: delivery.root, ids: delivery.ids, reference: delivery.tree }))
  return deliveries.length > 0
}

export const sendReviewToClaude = (originPaneId: string | null, root: string, message: ReviewMessage): void =>
  openWithPieces(originPaneId, [
    {
      id: nextPieceId(),
      kind: PieceKind.Review,
      label: `Revue · ${message.ids.length === 1 ? '1 remarque' : `${message.ids.length} remarques`}`,
      heading: 'Remarques de revue, envoyées en un seul message',
      body: message.text,
      review: { root, ids: message.ids, tree: message.tree },
    },
  ])

export const submitPrompt = (terminal: Terminal, blurAfter: boolean): void => {
  if (!terminal.modes.sendFocusMode) {
    terminal.input(SUBMIT)
    return
  }
  terminal.input(FOCUS_IN)
  window.setTimeout(() => {
    terminal.input(SUBMIT)
    if (blurAfter) {
      window.setTimeout(() => terminal.input(FOCUS_OUT), KEY_SPACING_MS)
    }
  }, KEY_SPACING_MS)
}

export const cancelSendToClaude = (): void => {
  const { request, close } = useClaudeSendStore.getState()
  close()
  useHostStore.getState().setStatus(SEND_CANCELLED)
  returnFocus(request?.originPaneId ?? null)
}

const paneHasFocus = (paneId: string): boolean => document.activeElement?.closest('[data-pane-id]')?.getAttribute('data-pane-id') === paneId

const deliverToNewClaude = (originPaneId: string, text: string, submit: boolean, pieces: ContextPiece[]): void => {
  const { setStatus } = useHostStore.getState()
  useClaudeSendStore.getState().close()
  setStatus(NEW_CLAUDE_STARTING)
  void openClaudeBeside(originPaneId).then((paneId) => {
    const terminal = paneId ? terminalRegistry.get(paneId)?.terminal : undefined
    if (paneId && terminal) {
      terminal.paste(text)
      confirmReviewPieces(pieces)
      if (pieces.length > 0) {
        markOnboarding(OnboardingStep.Show)
      }
      if (submit) {
        submitPrompt(terminal, !paneHasFocus(paneId))
      }
      setStatus(submit ? 'Envoyé au nouveau Claude.' : 'Inséré dans le prompt du nouveau Claude : complétez, puis Entrée.')
    } else {
      void navigator.clipboard.writeText(text).catch(() => undefined)
      setStatus(NEW_CLAUDE_NOT_READY, StatusLevel.Error)
    }
  })
}

export const deliverToClaude = (submit: boolean): void => {
  const { request, close } = useClaudeSendStore.getState()
  const { setStatus } = useHostStore.getState()
  if (!request) {
    return
  }
  const text = composeForClaude(request.pieces, request.message)
  const recipient = recipientsFor(request.originPaneId).find((candidate) => candidate.paneId === request.recipientId)
  const terminal = recipient ? terminalRegistry.get(recipient.paneId)?.terminal : undefined
  if (text.length === 0) {
    setStatus(NOTHING_TO_SEND, StatusLevel.Error)
  } else if (request.recipientId === NEW_CLAUDE && request.originPaneId) {
    deliverToNewClaude(request.originPaneId, text, submit, request.pieces)
  } else if (!recipient) {
    setStatus(NO_RECIPIENT, StatusLevel.Error)
  } else if (recipient.state === AgentState.Waiting) {
    setStatus(waitingRefusal(recipient), StatusLevel.Error)
  } else if (sendToConversation(recipient.paneId, text)) {
    close()
    confirmReviewPieces(request.pieces)
    if (request.pieces.length > 0) {
      markOnboarding(OnboardingStep.Show)
    }
    setStatus(`Envoyé à Claude « ${recipient.tabName} ».`)
    returnFocus(request.originPaneId)
  } else if (!terminal) {
    setStatus(NOT_STARTED, StatusLevel.Error)
  } else {
    close()
    terminal.paste(text)
    const fromReview = confirmReviewPieces(request.pieces)
    if (request.pieces.length > 0) {
      markOnboarding(OnboardingStep.Show)
    }
    if (submit) {
      submitPrompt(terminal, recipient.paneId !== request.originPaneId || fromReview)
      setStatus(`Envoyé à Claude « ${recipient.tabName} ».`)
      returnFocus(request.originPaneId)
    } else {
      setStatus(`Inséré dans le prompt de Claude « ${recipient.tabName} » : complétez, puis Entrée.`)
      if (fromReview) {
        useReviewStore.getState().close()
      }
      joinPane(recipient.paneId)
    }
  }
}
