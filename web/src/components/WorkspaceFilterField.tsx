import type { ChangeEvent, KeyboardEvent } from 'react'
import { changeWorkspaceFilter, closeWorkspaceFilter, runFirstFilterResult } from '../groups/workspaceFilterActions'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { InfoTip } from './InfoTip'
import { focusFirstPanelRow, focusWorkspacePanel } from './workspacePanel'

interface WorkspaceFilterFieldProps {
  text: string
  activeWorkspaceId: string
}

const FILTER_HELP = 'Cherche dans les noms des groupes, workspaces et onglets, les dossiers et branches des onglets et le texte des notes. ↓ parcourt les résultats, Entrée ouvre le premier, Échap vide puis ferme le filtre.'

export function WorkspaceFilterField({ text, activeWorkspaceId }: WorkspaceFilterFieldProps) {
  const handleClose = () => {
    closeWorkspaceFilter()
    requestAnimationFrame(() => focusWorkspacePanel(activeWorkspaceId))
  }
  const handleChange = (event: ChangeEvent<HTMLInputElement>) => changeWorkspaceFilter(event.target.value)
  const handleKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.nativeEvent.isComposing) {
      return
    }
    if (event.key === 'Escape') {
      event.preventDefault()
      if (text) {
        changeWorkspaceFilter('')
      } else {
        handleClose()
      }
    } else if (event.key === 'ArrowDown') {
      event.preventDefault()
      focusFirstPanelRow()
    } else if (event.key === 'Enter') {
      event.preventDefault()
      runFirstFilterResult()
    }
  }

  return (
    <div className="relative mx-[8px] mb-[6px] flex shrink-0 items-center">
      <Icon name={IconName.Search} size={12} className="pointer-events-none absolute left-[8px] text-tily-muted" />
      <input
        type="text"
        value={text}
        data-workspace-filter=""
        aria-label="Filtrer groupes, workspaces et onglets"
        placeholder="Filtrer…"
        spellCheck={false}
        className="h-[28px] w-full rounded-md border border-tily-line bg-tily-paper pr-[48px] pl-[26px] text-[13px] text-tily-ink outline-none placeholder:text-tily-muted focus:border-tily-focus"
        onChange={handleChange}
        onKeyDown={handleKeyDown}
      />
      <span className="absolute right-[4px] flex items-center gap-[4px]">
        <InfoTip text={FILTER_HELP} />
        <button
          type="button"
          className="flex size-[20px] cursor-pointer items-center justify-center rounded text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink"
          aria-label="Fermer le filtre"
          data-tip="Fermer le filtre (Échap)"
          onClick={handleClose}
        >
          <Icon name={IconName.Close} size={10} />
        </button>
      </span>
    </div>
  )
}
