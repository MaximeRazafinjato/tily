import { useShallow } from 'zustand/react/shallow'
import type { LineCommit } from '../bridge/lineHistoryMessages'
import { closeLineHistory, openLineCommit, taskOfBranches, useLineHistoryStore } from '../preview/lineHistoryActions'

const dateOf = (iso: string): string => new Date(iso).toLocaleDateString('fr-FR', { day: 'numeric', month: 'short', year: 'numeric' })

const initialsOf = (author: string): string =>
  author
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? '')
    .join('')

function CommitRow({ commit }: { commit: LineCommit }) {
  const task = taskOfBranches(commit.branches)
  const details = [commit.short, dateOf(commit.date), ...(task ? [`tâche « ${task} »`] : []), ...(commit.reference ? [commit.reference] : [])]
  const handleOpen = () => openLineCommit(commit.sha)
  return (
    <button type="button" data-line-commit={commit.short} className="flex w-full cursor-pointer items-start gap-[8px] px-[16px] py-[4px] text-left hover:bg-tily-green-hover" data-tip="Ouvrir dans le graphe" onClick={handleOpen}>
      <span className="mt-[1px] flex h-[20px] w-[20px] shrink-0 items-center justify-center rounded-full bg-tily-green-soft text-[9px] text-tily-green-deep" data-tip={`${commit.author} <${commit.email}>`}>
        {initialsOf(commit.author)}
      </span>
      <span className="flex min-w-0 flex-1 flex-col">
        <span className="truncate text-[12px] text-tily-ink">{commit.subject}</span>
        <span className="truncate text-[11px] text-tily-muted">{details.join(' · ')}</span>
      </span>
    </button>
  )
}

const FULL_SHA = /^([0-9a-f]{40})(\^?)$/

const revisionLabel = (revision: string | null): string => {
  if (!revision) {
    return ''
  }
  const sha = FULL_SHA.exec(revision)
  return ` · dans ${sha ? `${sha[1].slice(0, 7)}${sha[2]}` : revision}`
}

export function LineHistoryPanel({ paths }: { paths: string[] }) {
  const { shownPath, line, revision, history, error } = useLineHistoryStore(
    useShallow((state) => ({ shownPath: state.path, line: state.line, revision: state.revision, history: state.history, error: state.error })),
  )
  if (shownPath === null || !paths.includes(shownPath)) {
    return null
  }
  const count = history && !history.uncommitted ? ` · ${history.commits.length}${history.truncated ? '+' : ''} commit${history.commits.length > 1 ? 's' : ''}` : ''

  return (
    <section data-line-history="" aria-label={`Historique de la ligne ${line}`} className="flex max-h-[40%] shrink-0 flex-col border-t border-tily-line bg-tily-paper">
      <div className="flex h-[32px] shrink-0 items-center gap-[8px] pr-[8px] pl-[16px]">
        <span className="flex-1 text-[12px] font-semibold text-tily-ink">
          Historique de la ligne {line}
          {revisionLabel(revision)}
          {count && <span className="font-normal text-tily-muted">{count}</span>}
        </span>
        <button type="button" aria-label="Fermer l’historique" className="cursor-pointer rounded px-[6px] text-[12px] text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink" data-tip="Fermer" onClick={closeLineHistory}>
          ✕
        </button>
      </div>
      <div className="min-h-0 flex-1 overflow-y-auto pb-[6px]">
        {error && <p className="px-[16px] text-[12px] text-tily-error">{error}</p>}
        {!error && !history && <p className="px-[16px] text-[12px] text-tily-muted">Lecture de l’historique…</p>}
        {history?.uncommitted && <p className="px-[16px] text-[12px] text-tily-muted">Ligne modifiée, pas encore validée : elle n’a pas encore d’historique.</p>}
        {history && !history.uncommitted && history.commits.length === 0 && <p className="px-[16px] text-[12px] text-tily-muted">Aucun commit trouvé pour cette ligne.</p>}
        {history?.commits.map((commit) => <CommitRow key={commit.sha} commit={commit} />)}
      </div>
    </section>
  )
}
