import { useShallow } from 'zustand/react/shallow'
import type { ChangeEvent, KeyboardEvent } from 'react'
import type { SearchFile, SearchMatch, SearchQuery } from '../bridge/searchMessages'
import { searchFileKey } from '../search/searchFiles'
import { changeSearch, openSearchResult, openSearchResultInEditor, searchNow, sendSearchToClaude } from '../search/searchActions'
import { useSearchStore } from '../store/searchStore'

const TOGGLE = 'shrink-0 cursor-pointer rounded px-[6px] py-[1px] font-mono text-[11px]'
const TOGGLE_ON = `${TOGGLE} bg-tily-green-soft text-tily-green-deep`
const TOGGLE_OFF = `${TOGGLE} text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink`
const ACTION = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[1px] text-[11px] text-tily-ink hover:bg-tily-green-hover'

const SCOPE = 'cursor-pointer px-[8px] py-[1px] text-[11px]'
const SCOPE_ON = `${SCOPE} bg-tily-green-soft text-tily-green-deep`
const SCOPE_OFF = `${SCOPE} text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink`

const OPTIONS: { key: keyof Omit<SearchQuery, 'pattern' | 'allWorktrees'>; label: string; tip: string }[] = [
  { key: 'matchCase', label: 'Aa', tip: 'Respecter la casse' },
  { key: 'wholeWord', label: 'ab', tip: 'Mot entier' },
  { key: 'regex', label: '.*', tip: 'Expression régulière (syntaxe Perl de git grep)' },
]

const nameOf = (relative: string): string => relative.slice(relative.lastIndexOf('/') + 1)
const folderOf = (relative: string): string => (relative.includes('/') ? relative.slice(0, relative.lastIndexOf('/')) : '')

const countLabel = (total: number, files: number): string =>
  total === 0 ? 'Aucun résultat' : `${total} résultat${total > 1 ? 's' : ''} dans ${files} fichier${files > 1 ? 's' : ''}`

function MatchRow({ file, match }: { file: SearchFile; match: SearchMatch }) {
  const handleClick = () => openSearchResult(file.path, match.line)
  const handleKeyDown = (event: KeyboardEvent<HTMLButtonElement>) => {
    if (event.key === 'Enter' && event.ctrlKey) {
      event.preventDefault()
      openSearchResultInEditor(file.path, match.line, match.column)
    }
  }
  return (
    <button
      type="button"
      data-search-match={`${searchFileKey(file)}:${match.line}`}
      className="flex w-full cursor-pointer items-baseline gap-[8px] py-[1px] pr-[8px] pl-[22px] text-left hover:bg-tily-green-hover focus:bg-tily-green-hover focus:outline-none"
      data-tip="Entrée : aperçu à la ligne · Ctrl+Entrée : éditeur"
      onClick={handleClick}
      onKeyDown={handleKeyDown}
    >
      <span className="w-[32px] shrink-0 text-right font-mono text-[10px] text-tily-muted">{match.line}</span>
      <span className="min-w-0 flex-1 truncate font-mono text-[11px] text-tily-ink">{match.text}</span>
    </button>
  )
}

function FileResults({ file, collapsed }: { file: SearchFile; collapsed: boolean }) {
  const handleToggle = () => useSearchStore.getState().toggleFile(searchFileKey(file))
  return (
    <div data-search-file={searchFileKey(file)}>
      <button type="button" className="flex w-full cursor-pointer items-baseline gap-[6px] px-[8px] py-[2px] text-left hover:bg-tily-green-hover" aria-expanded={!collapsed} onClick={handleToggle}>
        <span className="w-[10px] shrink-0 text-[10px] text-tily-muted">{collapsed ? '▸' : '▾'}</span>
        {file.worktree && <span className="max-w-[40%] shrink-0 truncate rounded bg-tily-panel px-[5px] text-[10px] text-tily-ink-soft" data-tip={`Worktree de ${file.worktree}`}>{file.worktree}</span>}
        <span className="shrink-0 text-[12px] text-tily-ink">{nameOf(file.relative)}</span>
        <span className="min-w-0 flex-1 truncate text-[11px] text-tily-muted">{folderOf(file.relative)}</span>
        <span className="shrink-0 rounded bg-tily-green-soft px-[5px] text-[10px] text-tily-green-deep">{file.matches.length}</span>
      </button>
      {!collapsed && file.matches.map((match) => <MatchRow key={`${match.line}:${match.column}`} file={file} match={match} />)}
    </div>
  )
}

export function SearchPanel({ root }: { root: string }) {
  const { pattern, running, result, error, collapsed, allWorktrees, ...options } = useSearchStore(
    useShallow((state) => ({ pattern: state.pattern, matchCase: state.matchCase, wholeWord: state.wholeWord, regex: state.regex, allWorktrees: state.allWorktrees, running: state.running, result: state.result, error: state.error, collapsed: state.collapsed })),
  )
  const handleCurrentScope = () => changeSearch(root, { allWorktrees: false })
  const handleAllScope = () => changeSearch(root, { allWorktrees: true })
  const handlePatternChange = (event: ChangeEvent<HTMLInputElement>) => changeSearch(root, { pattern: event.target.value })
  const handlePatternKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'Enter') {
      event.preventDefault()
      searchNow(root)
    }
  }

  return (
    <div data-search-panel="" className="flex min-h-0 flex-1 flex-col">
      <div className="flex shrink-0 flex-col gap-[6px] px-[12px] pb-[8px]">
        <div className="flex items-center gap-[2px] rounded border border-tily-line bg-tily-panel pr-[4px] focus-within:border-tily-green">
          <input
            data-search-input=""
            aria-label="Texte à chercher dans le projet"
            placeholder="Chercher dans le projet"
            className="min-w-0 flex-1 bg-transparent px-[8px] py-[4px] text-[12px] text-tily-ink outline-none"
            value={pattern}
            spellCheck={false}
            onChange={handlePatternChange}
            onKeyDown={handlePatternKeyDown}
          />
          {OPTIONS.map((option) => (
            <button key={option.key} type="button" aria-pressed={options[option.key]} className={options[option.key] ? TOGGLE_ON : TOGGLE_OFF} data-tip={option.tip} onClick={() => changeSearch(root, { [option.key]: !options[option.key] })}>
              {option.label}
            </button>
          ))}
        </div>
        <div role="group" aria-label="Portée de la recherche" className="flex self-start overflow-hidden rounded border border-tily-line">
          <button type="button" aria-pressed={!allWorktrees} className={allWorktrees ? SCOPE_OFF : SCOPE_ON} data-tip="Le dépôt ou le worktree du pane actif" onClick={handleCurrentScope}>
            Ce worktree
          </button>
          <button type="button" aria-pressed={allWorktrees} className={allWorktrees ? SCOPE_ON : SCOPE_OFF} data-tip="Tous les worktrees du dépôt, le courant en premier (20 au plus)" onClick={handleAllScope}>
            Tous les worktrees
          </button>
        </div>
        <div className="flex items-center gap-[6px] text-[11px] text-tily-muted" data-search-status="">
          <span className="min-w-0 flex-1 truncate">
            {error ?? (running ? 'Recherche…' : result ? `${countLabel(result.total, result.files.length)}${result.truncated ? ' (premiers résultats seulement)' : ''}` : 'Fichiers suivis et non ignorés du dépôt du pane actif.')}
          </span>
          {result && result.total > 0 && (
            <button type="button" className={ACTION} data-tip="Joint ces résultats à un message pour Claude" onClick={sendSearchToClaude}>
              Envoyer à Claude
            </button>
          )}
        </div>
      </div>
      <div className="min-h-0 flex-1 overflow-y-auto pb-[8px]">
        {result?.files.map((file) => <FileResults key={searchFileKey(file)} file={file} collapsed={collapsed[searchFileKey(file)] === true} />)}
      </div>
    </div>
  )
}
