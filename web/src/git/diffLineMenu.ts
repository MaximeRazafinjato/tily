import type { GitDiff, GitDiffLine } from '../bridge/gitMessages'
import type { ActionMenuItem } from '../components/ActionMenu'
import { showLineHistory } from '../preview/lineHistoryActions'
import { absolutePath } from './gitLabels'

export interface DiffLineMenu {
  x: number
  y: number
  items: ActionMenuItem[]
}

export const diffLineItems = (root: string, diff: GitDiff, line: GitDiffLine, commit: string | undefined): ActionMenuItem[] => {
  const added = line.new
  const removed = line.old
  if (added) {
    return [{ id: 'line-history', label: `Historique de la ligne ${added}`, run: () => showLineHistory(absolutePath(root, diff.path), added, commit) }]
  }
  if (removed) {
    return [{ id: 'line-history-old', label: `Historique de la ligne ${removed} supprimée`, run: () => showLineHistory(absolutePath(root, diff.oldPath ?? diff.path), removed, commit ? `${commit}^` : 'HEAD') }]
  }
  return []
}
