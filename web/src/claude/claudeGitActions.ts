import { GitDiffLineKind, GitDiffSource, type GitDiffLine } from '../bridge/gitMessages'
import { diffRowsOf } from '../git/gitDiffRows'
import { folderName } from '../model/session'
import { useGitStore } from '../store/gitStore'
import { boundedExtract, KeptLines, PieceKind } from './claudeContext'
import { sendExtractToClaude } from './claudeSendActions'

const SOURCE_LABELS: Record<GitDiffSource, string> = {
  [GitDiffSource.Unstaged]: 'non stagées',
  [GitDiffSource.Staged]: 'stagées',
  [GitDiffSource.Commit]: 'du commit',
}

const LINE_PREFIXES: Record<GitDiffLineKind, string> = {
  [GitDiffLineKind.Added]: '+',
  [GitDiffLineKind.Removed]: '-',
  [GitDiffLineKind.Context]: ' ',
  [GitDiffLineKind.Note]: '\\',
}

const WINDOWS_SEPARATOR = '\\'

const absolutePath = (root: string | undefined, path: string): string =>
  root ? `${root.replace(/[\\/]+$/, '')}${WINDOWS_SEPARATOR}${path.replace(/\//g, WINDOWS_SEPARATOR)}` : path

const rangeLabel = (lines: GitDiffLine[]): string => {
  const numbers = lines.map((line) => line.new ?? line.old).filter((value): value is number => value !== undefined)
  return numbers.length === 0 ? '' : ` (lignes ${Math.min(...numbers)} à ${Math.max(...numbers)})`
}

export const sendDiffSelectionToClaude = (): void => {
  const { diff, file, diffSelection, state } = useGitStore.getState()
  if (!diff || !file) {
    return
  }
  const rows = diffRowsOf(diff)
  const lines = [...diffSelection.rows]
    .sort((a, b) => a - b)
    .map((index) => rows[index]?.line)
    .filter((line): line is GitDiffLine => line !== undefined)
  if (lines.length === 0) {
    return
  }
  const commit = file.commit ? ` ${file.commit.slice(0, 8)}` : ''
  sendExtractToClaude({
    kind: PieceKind.DiffLines,
    label: `Diff de ${folderName(file.path)} · ${lines.length === 1 ? '1 ligne' : `${lines.length} lignes`}`,
    heading: `Modifications ${SOURCE_LABELS[file.source]}${commit} de ${absolutePath(state?.root, file.path)}${rangeLabel(lines)} :`,
    body: boundedExtract(lines.map((line) => `${LINE_PREFIXES[line.kind]}${line.text}`).join('\n'), KeptLines.First),
  })
}
