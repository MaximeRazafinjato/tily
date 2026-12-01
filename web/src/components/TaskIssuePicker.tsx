import { useEffect, useState, type ChangeEvent } from 'react'
import { ForgeKind, type ForgeIssueList } from '../bridge/forgeMessages'
import { loadTaskIssues, pickTaskIssue } from '../task/taskIssues'

interface TaskIssuePickerProps {
  repository: string
  chosen: number | null
}

const SEARCH_DELAY_MS = 350
const FIELD = 'min-w-0 flex-1 rounded border border-tily-line bg-tily-paper px-2.5 py-1 text-[12px] text-tily-ink outline-none focus:border-tily-green'
const FORGE_NAMES: Record<ForgeKind, string> = { [ForgeKind.GitHub]: 'GitHub', [ForgeKind.GitLab]: 'GitLab' }

export function TaskIssuePicker({ repository, chosen }: TaskIssuePickerProps) {
  const [mine, setMine] = useState(true)
  const [search, setSearch] = useState('')
  const [list, setList] = useState<ForgeIssueList | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)

  useEffect(() => {
    if (!repository) {
      return
    }
    let alive = true
    const timer = window.setTimeout(() => {
      setLoading(true)
      loadTaskIssues(repository, mine, search).then(
        (loaded) => {
          if (alive) {
            setList(loaded)
            setError(null)
            setLoading(false)
          }
        },
        (failure: Error) => {
          if (alive) {
            setError(failure.message)
            setLoading(false)
          }
        },
      )
    }, SEARCH_DELAY_MS)
    return () => {
      alive = false
      window.clearTimeout(timer)
    }
  }, [repository, mine, search])

  const handleSearch = (event: ChangeEvent<HTMLInputElement>) => setSearch(event.target.value)
  const handleMine = (event: ChangeEvent<HTMLInputElement>) => setMine(event.target.checked)
  const empty = mine ? 'Aucune issue ouverte ne vous est assignée.' : 'Aucune issue ouverte.'

  return (
    <div data-task-issues="" className="flex flex-col gap-2 rounded border border-tily-line p-2">
      <div className="flex items-center gap-2 text-[11px] text-tily-muted">
        <span className="shrink-0">{list ? `Issue · ${FORGE_NAMES[list.forge.kind]} ${list.forge.project}` : 'Issue'}</span>
        <input aria-label="Chercher une issue" className={FIELD} value={search} placeholder="Chercher" onChange={handleSearch} />
        <label className="flex shrink-0 cursor-pointer items-center gap-[6px] text-tily-ink-soft">
          <input type="checkbox" checked={mine} className="accent-[var(--color-tily-green)]" onChange={handleMine} />
          assignées à moi
        </label>
      </div>
      <ul className="max-h-[200px] overflow-y-auto">
        {error && <li className="px-1 py-1 text-[12px] text-tily-error">{error}</li>}
        {!error && loading && !list && <li className="px-1 py-1 text-[12px] text-tily-muted">Lecture des issues…</li>}
        {!error && list?.issues.length === 0 && <li className="px-1 py-1 text-[12px] text-tily-muted">{empty}</li>}
        {!error &&
          list?.issues.map((issue) => (
            <li key={issue.number}>
              <button
                type="button"
                aria-pressed={chosen === issue.number}
                data-issue={issue.number}
                className={`flex w-full cursor-pointer items-baseline gap-2 rounded px-2 py-[5px] text-left text-[12px] ${chosen === issue.number ? 'bg-tily-green-soft text-tily-ink' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`}
                onClick={() => pickTaskIssue(issue)}
              >
                <span className="shrink-0 font-mono text-[11px] text-tily-muted">#{issue.number}</span>
                <span className="min-w-0 flex-1 truncate">{issue.title}</span>
                {issue.labels.slice(0, 3).map((label) => (
                  <span key={label} className="shrink-0 rounded-full bg-tily-paper px-[6px] text-[10px] text-tily-muted">
                    {label}
                  </span>
                ))}
              </button>
            </li>
          ))}
      </ul>
    </div>
  )
}
