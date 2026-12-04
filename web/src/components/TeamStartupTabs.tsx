import type { ChangeEvent } from 'react'
import { changeTeamConfig, type TeamStartupTab } from '../team/teamConfigActions'

const FIELD = 'min-w-0 rounded border border-tily-line bg-tily-paper px-2 py-1 text-[12px] text-tily-ink outline-none focus:border-tily-green'
const SMALL = 'shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[11px] text-tily-ink hover:bg-tily-green-hover disabled:cursor-default disabled:opacity-50'
const MAX_TABS = 6

const replaceTab = (index: number, tab: TeamStartupTab) =>
  changeTeamConfig((config) => ({ ...config, startup: { tabs: config.startup.tabs.map((current, position) => (position === index ? tab : current)) } }))

const removeTab = (index: number) => changeTeamConfig((config) => ({ ...config, startup: { tabs: config.startup.tabs.filter((_, position) => position !== index) } }))

const handleAdd = () => changeTeamConfig((config) => ({ ...config, startup: { tabs: [...config.startup.tabs, { name: '', command: '' }] } }))

function StartupRow({ tab, index }: { tab: TeamStartupTab; index: number }) {
  const browser = tab.url !== undefined && tab.url !== null
  const handleName = (event: ChangeEvent<HTMLInputElement>) => replaceTab(index, { ...tab, name: event.target.value })
  const handleKind = (event: ChangeEvent<HTMLSelectElement>) => replaceTab(index, event.target.value === 'url' ? { name: tab.name, url: tab.command ?? '' } : { name: tab.name, command: tab.url ?? '' })
  const handleValue = (event: ChangeEvent<HTMLInputElement>) => replaceTab(index, browser ? { name: tab.name, url: event.target.value } : { name: tab.name, command: event.target.value })
  const handleRemove = () => removeTab(index)
  return (
    <li data-team-startup={index} className="flex items-center gap-2">
      <input aria-label="Nom de l’onglet" className={`${FIELD} w-[120px]`} value={tab.name} placeholder="Serveur" onChange={handleName} />
      <select aria-label="Type d’onglet" className={FIELD} value={browser ? 'url' : 'command'} onChange={handleKind}>
        <option value="command">Commande</option>
        <option value="url">Navigateur</option>
      </select>
      <input aria-label={browser ? 'Adresse' : 'Commande'} className={`${FIELD} flex-1 font-mono`} value={(browser ? tab.url : tab.command) ?? ''} placeholder={browser ? 'http://localhost:5173' : 'pnpm dev'} onChange={handleValue} />
      <button type="button" className={SMALL} aria-label="Retirer l’onglet" onClick={handleRemove}>
        ✕
      </button>
    </li>
  )
}

export function TeamStartupTabs({ tabs }: { tabs: TeamStartupTab[] }) {
  return (
    <div className="flex flex-col gap-2">
      <p className="text-[12px] text-tily-ink-soft">Onglets ouverts avec le workspace d’une tâche, après celui de Claude : une commande lancée dans le worktree (sur confiance), ou un pane navigateur.</p>
      <ul className="flex flex-col gap-[6px]">
        {tabs.map((tab, index) => (
          <StartupRow key={index} tab={tab} index={index} />
        ))}
      </ul>
      <button type="button" className={`${SMALL} self-start`} disabled={tabs.length >= MAX_TABS} onClick={handleAdd}>
        Ajouter un onglet
      </button>
    </div>
  )
}
