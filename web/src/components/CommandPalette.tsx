import { useMemo, useState } from 'react'
import { useShallow } from 'zustand/react/shallow'
import type { ShellProfile } from '../bridge/messages'
import { activePane, activeTab, activeWorkspace, type Session } from '../model/session'
import { contentEmptyMessage, contentPattern, contentSearchItems } from '../palette/contentSearchItems'
import { buildPaletteItems, type PaletteItem } from '../palette/paletteItems'
import { changeSearch } from '../search/searchActions'
import { useSearchStore } from '../store/searchStore'
import { SearchDialog } from './SearchDialog'

interface CommandPaletteProps {
  session: Session
  shells: ShellProfile[]
  onClose: () => void
  onRun: (item: PaletteItem) => void
  onToggleFavorite: (commandId: string) => string | null
}

const activeFolder = (session: Session): string | undefined => {
  const workspace = activeWorkspace(session)
  return workspace ? activePane(activeTab(workspace)).path : undefined
}

export function CommandPalette({ session, shells, onClose, onRun, onToggleFavorite }: CommandPaletteProps) {
  const items = useMemo(() => buildPaletteItems(session, shells), [session, shells])
  const [notice, setNotice] = useState<string | null>(null)
  const [query, setQuery] = useState('')
  const search = useSearchStore(useShallow((state) => ({ result: state.result, running: state.running, error: state.error })))
  const pattern = contentPattern(query)
  const contentItems = useMemo(() => (pattern ? contentSearchItems(search.result) : []), [pattern, search.result])
  const handleToggleFavorite = (item: PaletteItem) => setNotice(onToggleFavorite(item.id))
  const handleQueryChange = (value: string) => {
    setQuery(value)
    const next = contentPattern(value)
    const folder = activeFolder(session)
    if (next !== null && folder) {
      changeSearch(folder, { pattern: next })
    }
  }

  return (
    <SearchDialog
      label="Commandes et navigation"
      placeholder="Commande, workspace, onglet ou pane… (# pour chercher dans le contenu)"
      emptyMessage={pattern === null ? 'Aucun résultat.' : contentEmptyMessage(pattern, search.running, search.error)}
      items={pattern === null ? items : search.running ? [] : contentItems}
      unfiltered={pattern !== null}
      onQueryChange={handleQueryChange}
      onClose={onClose}
      onRun={onRun}
      onToggleFavorite={handleToggleFavorite}
      notice={notice}
    />
  )
}
