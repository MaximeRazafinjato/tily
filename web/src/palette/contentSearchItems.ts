import { RightPanelView } from '../model/session'
import { openPanelView } from '../panel/rightPanel'
import { openSearchResult } from '../search/searchActions'
import { searchFileKey, searchFileLabel } from '../search/searchFiles'
import type { SearchResult } from '../store/searchStore'
import { PaletteKind, type PaletteItem } from './paletteItems'

export const CONTENT_PREFIX = '#'

const MAX_SHOWN = 8

export const contentPattern = (query: string): string | null => (query.startsWith(CONTENT_PREFIX) ? query.slice(CONTENT_PREFIX.length).trim() : null)

const openSearchView = (): void => openPanelView(RightPanelView.Search)

const openContentResult = (path: string, line: number): void => {
  openSearchView()
  openSearchResult(path, line)
}

export const contentSearchItems = (result: SearchResult | null): PaletteItem[] => {
  if (!result || result.total === 0) {
    return []
  }
  const items: PaletteItem[] = result.files
    .flatMap((file) => file.matches.map((match) => ({ file, match })))
    .slice(0, MAX_SHOWN)
    .map(({ file, match }) => ({
      id: `content-${searchFileKey(file)}:${match.line}:${match.column}`,
      kind: PaletteKind.Content,
      label: `${searchFileLabel(file)}:${match.line}`,
      hint: match.text,
      run: () => openContentResult(file.path, match.line),
    }))
  items.push({
    id: 'content-search-view',
    kind: PaletteKind.Content,
    label: `Ouvrir dans la vue Recherche · ${result.total} résultat${result.total > 1 ? 's' : ''}${result.truncated ? ' ou plus' : ''}`,
    run: openSearchView,
  })
  return items
}

export const contentEmptyMessage = (pattern: string, running: boolean, error: string | null): string => {
  if (!pattern) {
    return 'Tapez le texte à chercher dans le contenu du projet après #.'
  }
  return error ?? (running ? 'Recherche dans le contenu du projet…' : 'Aucun résultat dans le contenu du projet.')
}
