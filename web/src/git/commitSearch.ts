import { RightPanelView } from '../model/session'
import { focusActivePane } from '../explorer/fileExplorerActions'
import { openPanelView } from '../panel/rightPanel'
import { useCommitPickerStore } from '../store/commitPickerStore'
import { useGitStore } from '../store/gitStore'
import { focusGitGraph } from './gitFocus'
import { revealCommit } from './gitRequests'

export const canSearchCommits = (): boolean => {
  const { path, resolved, state, history } = useGitStore.getState()
  return path !== '' && path === resolved && Boolean(state && history && history.commits.length > 0)
}

export const openCommitPicker = (): void => useCommitPickerStore.getState().setOpen(true)

export const closeCommitPicker = (): void => {
  useCommitPickerStore.getState().setOpen(false)
  if (!focusGitGraph()) {
    focusActivePane()
  }
}

export const goToCommit = (sha: string): void => {
  useCommitPickerStore.getState().setOpen(false)
  openPanelView(RightPanelView.Git)
  revealCommit(sha)
}

const REVEAL_WAIT_MS = 15_000

export const goToCommitWhenReady = (sha: string): void => {
  openPanelView(RightPanelView.Git)
  if (canSearchCommits()) {
    revealCommit(sha)
    return
  }
  let timer = 0
  const stop = useGitStore.subscribe(() => {
    if (canSearchCommits()) {
      window.clearTimeout(timer)
      stop()
      revealCommit(sha)
    }
  })
  timer = window.setTimeout(stop, REVEAL_WAIT_MS)
}
