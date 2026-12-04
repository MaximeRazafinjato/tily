import { bridge } from '../bridge/bridge'
import { ForgeKind, type MergeRequest } from '../bridge/forgeMessages'
import { closeReviewPublish } from './reviewPublishActions'
import { WorktreeBranchMode } from '../bridge/worktreeMessages'
import { openWorktreeDialog } from '../worktree/worktreeActions'
import type { GitDiff } from '../bridge/gitMessages'
import { ReviewScope, type ReviewFile, type ReviewSummary, type ReviewTurn } from '../bridge/reviewMessages'
import { activeTab, activeWorkspace, findPane } from '../model/session'
import { useHostStore } from '../store/hostStore'
import { useReviewStore } from '../store/reviewStore'
import { useSessionStore } from '../store/sessionStore'
import { focusPane } from '../terminal/terminalActions'

const NO_PANE = 'Aucun pane actif : rien à relire.'

const activePaneId = (): string | undefined => {
  const { session } = useSessionStore.getState()
  const workspace = session ? activeWorkspace(session) : undefined
  return workspace ? activeTab(workspace).active : undefined
}

const firstUnseen = (summary: ReviewSummary, after?: string): ReviewFile | undefined => {
  const start = after ? summary.files.findIndex((file) => file.path === after) + 1 : 0
  return [...summary.files.slice(start), ...summary.files.slice(0, start)].find((file) => !file.seen && file.path !== after)
}

export const requestReview = (scope: ReviewScope): void => {
  const { folder, requestSummary, turn, mergeRequest } = useReviewStore.getState()
  if (folder && scope === ReviewScope.MergeRequest && mergeRequest) {
    bridge.send({ type: 'review.open', request: requestSummary(scope), path: folder, scope, reviewTarget: mergeRequest })
  } else if (folder && scope === ReviewScope.Turn && turn) {
    bridge.send({ type: 'review.open', request: requestSummary(scope), path: folder, scope, commit: turn.from, reference: turn.to, title: turn.label })
  } else if (folder && scope !== ReviewScope.Turn && scope !== ReviewScope.MergeRequest) {
    bridge.send({ type: 'review.open', request: requestSummary(scope), path: folder, scope })
  }
}

export const openTurnReview = (paneId: string | null, folder: string, turn: ReviewTurn): void => {
  const store = useReviewStore.getState()
  store.start(folder, paneId)
  store.setTurn(turn)
  requestReview(ReviewScope.Turn)
}

export const openMergeRequestReview = (folder: string, kind: ForgeKind | undefined, item: MergeRequest): void => {
  const store = useReviewStore.getState()
  if (store.open) {
    store.close()
  }
  closeReviewPublish()
  store.start(folder, activePaneId() ?? null)
  store.setMergeRequest({
    number: item.number,
    reference: item.reference,
    title: item.title,
    author: item.author.name || item.author.login,
    source: item.sourceBranch,
    target: item.targetBranch,
    url: item.url,
    kind: kind ?? ForgeKind.GitHub,
  })
  requestReview(ReviewScope.MergeRequest)
}

export const testMergeRequestInWorktree = (): void => {
  const { summary, mergeRequest } = useReviewStore.getState()
  if (!summary || !mergeRequest) {
    return
  }
  closeReview()
  openWorktreeDialog(summary.root, {
    branch: `revue/${mergeRequest.number}`,
    mode: WorktreeBranchMode.New,
    base: `refs/tily/revues/${mergeRequest.number}/source`,
    claudePrompt: `Installe et lance l’application de ${mergeRequest.reference} « ${mergeRequest.title} » pour que je la teste, sans rien modifier ni pousser.`,
  })
}

export const closeReview = (): void => {
  const { originPaneId, close } = useReviewStore.getState()
  closeReviewPublish()
  close()
  if (originPaneId) {
    focusPane(originPaneId)
  }
}

export const openReview = (paneId: string | undefined = activePaneId()): void => {
  const store = useReviewStore.getState()
  if (store.open) {
    closeReview()
    return
  }
  const { session } = useSessionStore.getState()
  const pane = session && paneId ? findPane(session, paneId) : undefined
  if (!pane) {
    useHostStore.getState().setStatus(NO_PANE)
    return
  }
  closeReviewPublish()
  store.start(pane.path, pane.id)
  requestReview(ReviewScope.Branch)
}

export const selectReviewFile = (path: string | null): void => {
  const store = useReviewStore.getState()
  const request = store.select(path)
  const file = store.summary?.files.find((candidate) => candidate.path === path)
  if (store.summary && file) {
    bridge.send({ type: 'review.diff', request, path: store.summary.root, commit: store.summary.from, reference: store.summary.to, file: file.path, oldFile: file.oldPath })
  }
}

export const receiveReviewSummary = (request: number, summary: ReviewSummary | undefined): void => {
  const store = useReviewStore.getState()
  if (!store.open || request !== store.request || !summary) {
    return
  }
  const previous = store.summary
  store.receiveSummary(summary)
  const selected = summary.files.find((file) => file.path === store.selected)
  if (!selected) {
    selectReviewFile(firstUnseen(summary)?.path ?? summary.files[0]?.path ?? null)
  } else if (previous?.to !== summary.to || previous.from !== summary.from) {
    selectReviewFile(selected.path)
  }
}

export const receiveReviewDiff = (request: number, diff: GitDiff): void => {
  const store = useReviewStore.getState()
  if (request === store.diffRequest) {
    store.receiveDiff(diff)
  }
}

export const receiveReviewFailed = (request: number, message: string): void => {
  const store = useReviewStore.getState()
  if (request === store.request) {
    store.fail(message)
  } else if (request === store.diffRequest) {
    store.failDiff(message)
  }
}

export const toggleReviewSeen = (path: string | null = useReviewStore.getState().selected): void => {
  const { summary, request } = useReviewStore.getState()
  const file = summary?.files.find((candidate) => candidate.path === path)
  if (!summary || !file) {
    return
  }
  bridge.send({ type: 'review.seen', request, path: summary.root, file: file.path, enabled: !file.seen })
  const next = file.seen ? undefined : firstUnseen(summary, file.path)
  if (next) {
    selectReviewFile(next.path)
  }
}

export const moveReviewFile = (step: 1 | -1): void => {
  const { summary, selected } = useReviewStore.getState()
  if (!summary || summary.files.length === 0) {
    return
  }
  const index = summary.files.findIndex((file) => file.path === selected)
  const next = Math.min(summary.files.length - 1, Math.max(0, index + step))
  if (next !== index) {
    selectReviewFile(summary.files[next].path)
  }
}
