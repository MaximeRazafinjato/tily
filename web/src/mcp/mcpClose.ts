import { panesOf } from '../model/session'
import { commandTracking } from '../terminal/commandOutput'
import { queryActivity } from '../terminal/paneActivity'
import { closePaneWithoutAsking, closeTabWithoutAsking } from '../terminal/tabLifecycle'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { textArgument, type McpArguments } from './mcpArguments'
import { ownsPane, ownsTab, paneTarget, requireConsent, tabTarget, type McpCaller } from './mcpConsent'
import { isTerminalLive, locationOf, placeOf, requirePlace, requireSession, requireTab } from './mcpPanes'
import { restoreHint } from '../keyboard/shortcutLabels'

const OWN_PANE = 'Vous ne pouvez pas fermer votre propre pane ni son onglet : Claude Code s’y exécute.'

enum ClosedKind {
  Pane = 'pane',
  Tab = 'tab',
}

interface McpClosed {
  kind: ClosedKind
  id: string
  asked: boolean
  message: string
}

const busyLines = async (paneIds: string[]): Promise<string[]> => {
  const started = paneIds.filter((paneId) => isTerminalLive(terminalRegistry.get(paneId)))
  const commands = started.flatMap((paneId) => {
    const handle = terminalRegistry.get(paneId)
    const running = handle ? commandTracking(handle.terminal).running : null
    return running?.command ? [running.command] : []
  })
  const programs = [...new Set((await queryActivity(started)).flatMap((activity) => activity.processes))]
  return [...commands.map((command) => `Commande en cours : ${command}`), ...(programs.length > 0 ? [`Programmes en cours : ${programs.join(', ')}`] : [])]
}

const closePane = async (paneId: string, caller: McpCaller): Promise<McpClosed> => {
  const place = requirePlace(paneId)
  if (paneId === caller.pane) {
    throw new Error(OWN_PANE)
  }
  const busy = await busyLines([paneId])
  const asked = !ownsPane(caller, place) || busy.length > 0
  if (asked) {
    await requireConsent({ caller: caller.pane, action: 'Fermer le pane et arrêter ses programmes', target: paneTarget(place, caller), detail: busy.join('\n') || undefined })
  }
  const current = placeOf(requireSession(), paneId)
  if (!current) {
    return { kind: ClosedKind.Pane, id: paneId, asked, message: 'Le pane était déjà fermé.' }
  }
  const location = locationOf(current, caller.quarantine)
  closePaneWithoutAsking(paneId)
  return { kind: ClosedKind.Pane, id: paneId, asked, message: `Pane de « ${location} » fermé.` }
}

const closeTab = async (tabId: string, caller: McpCaller): Promise<McpClosed> => {
  const { workspace, tab } = requireTab(tabId)
  const panes = panesOf(tab.tree)
  if (caller.pane && panes.some((pane) => pane.id === caller.pane)) {
    throw new Error(OWN_PANE)
  }
  const busy = await busyLines(panes.map((pane) => pane.id))
  const asked = !ownsTab(caller, workspace, tab) || busy.length > 0
  if (asked) {
    const count = panes.length === 1 ? 'son pane' : `ses ${panes.length} panes`
    await requireConsent({
      caller: caller.pane,
      action: `Fermer l’onglet et ${count}, et arrêter leurs programmes`,
      target: tabTarget(workspace, tab, caller),
      detail: busy.join('\n') || undefined,
    })
  }
  const still = requireSession().workspaces.some((candidate) => candidate.tabs.some((current) => current.id === tabId))
  if (!still) {
    return { kind: ClosedKind.Tab, id: tabId, asked, message: 'L’onglet était déjà fermé.' }
  }
  const location = locationOf(requireTab(tabId), caller.quarantine)
  closeTabWithoutAsking(tabId)
  return { kind: ClosedKind.Tab, id: tabId, asked, message: `Onglet « ${location} » fermé ; l’utilisateur peut le rouvrir par ${restoreHint()}.` }
}

export const closeElement = async (values: McpArguments, caller: McpCaller): Promise<McpClosed> => {
  const paneId = textArgument(values, 'pane')
  const tabId = textArgument(values, 'tab')
  if (Boolean(paneId) === Boolean(tabId)) {
    throw new Error('Indiquez un seul élément à fermer : pane ou tab.')
  }
  return paneId ? closePane(paneId, caller) : closeTab(tabId as string, caller)
}
