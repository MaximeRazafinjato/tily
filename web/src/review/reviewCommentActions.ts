import { bridge } from '../bridge/bridge'
import { ReviewScope, type ReviewMessage } from '../bridge/reviewMessages'
import { sendReviewToClaude } from '../claude/claudeSendActions'
import { useHostStore } from '../store/hostStore'
import { linesRange, useReviewStore } from '../store/reviewStore'
import { requestReview, selectReviewFile } from './reviewActions'
import { openReviewPublish } from './reviewPublishActions'

const NO_LINE = 'Choisissez d’abord une ligne du diff (clic, Maj + clic pour une plage), puis C.'
const EMPTY_COMMENT = 'Remarque vide : écrivez ce que Claude doit changer.'
const NO_DRAFT = 'Aucune remarque en brouillon à envoyer.'

export const pickReviewLine = (line: number, extend: boolean): void => {
  const { lines, selectLines } = useReviewStore.getState()
  selectLines(extend && lines ? { anchor: lines.anchor, cursor: line } : { anchor: line, cursor: line })
}

export const startReviewComment = (): void => {
  const { lines, selected, openComposer } = useReviewStore.getState()
  if (!lines || !selected) {
    useHostStore.getState().setStatus(NO_LINE)
    return
  }
  openComposer({ id: null, path: selected, ...linesRange(lines), text: '' })
}

export const editReviewComment = (id: string): void => {
  const { summary, openComposer } = useReviewStore.getState()
  const comment = summary?.comments.find((candidate) => candidate.id === id)
  if (comment) {
    openComposer({ id, path: comment.path, line: comment.line, endLine: comment.endLine, text: comment.text })
  }
}

export const showReviewComment = (id: string): void => {
  const { summary, selected, selectLines } = useReviewStore.getState()
  const comment = summary?.comments.find((candidate) => candidate.id === id)
  if (!comment) {
    return
  }
  if (comment.path !== selected) {
    selectReviewFile(comment.path)
  }
  selectLines({ anchor: comment.line, cursor: comment.endLine })
}

export const saveReviewComment = (): void => {
  const { composer, summary, request, closeComposer, selectLines } = useReviewStore.getState()
  if (!composer || !summary) {
    return
  }
  if (composer.text.trim().length === 0) {
    useHostStore.getState().setStatus(EMPTY_COMMENT)
    return
  }
  bridge.send({ type: 'review.comment', request, path: summary.root, file: composer.path, line: composer.line, endLine: composer.endLine, body: composer.text, id: composer.id ?? undefined })
  closeComposer()
  selectLines(null)
}

export const deleteReviewComment = (id: string): void => {
  const { summary, request } = useReviewStore.getState()
  if (summary) {
    bridge.send({ type: 'review.uncomment', request, path: summary.root, id })
  }
}

export const resolveReviewComment = (id: string, resolved: boolean): void => {
  const { summary, request } = useReviewStore.getState()
  if (summary) {
    bridge.send({ type: 'review.resolve', request, path: summary.root, id, enabled: resolved })
  }
}

export const resendReviewComment = (id: string): void => {
  const { summary, request } = useReviewStore.getState()
  if (summary) {
    bridge.send({ type: 'review.resend', request, path: summary.root, id })
  }
}

export const receiveReviewChanged = (root: string): void => {
  const { open, summary, scope } = useReviewStore.getState()
  if (open && summary && summary.root.toLowerCase() === root.toLowerCase()) {
    requestReview(scope)
  }
}

export const sendReviewRemarks = (): void => {
  const { summary, request } = useReviewStore.getState()
  if (summary?.scope === ReviewScope.MergeRequest) {
    openReviewPublish()
    return
  }
  if (!summary || summary.draftCount === 0) {
    useHostStore.getState().setStatus(NO_DRAFT)
    return
  }
  bridge.send({ type: 'review.compose', request, path: summary.root })
}

export const receiveReviewComposed = (request: number, message: ReviewMessage): void => {
  const { request: current, summary, originPaneId } = useReviewStore.getState()
  if (request === current && summary) {
    sendReviewToClaude(originPaneId, summary.root, message)
  }
}
