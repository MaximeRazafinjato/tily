import type { BrowserCapture, BrowserConsoleEntry, BrowserEntries, BrowserLogLevel, BrowserNavigation, BrowserNetworkEntry, BrowserState } from '../bridge/browserMessages'
import { isBrowserStarted } from '../browser/browserLayer'
import { requestBrowser } from '../browser/browserRequests'
import { BLANK_PAGE, BrowserViewport } from '../model/browser'
import { createOwnedBrowserPane, isBrowserPane, splitLeaf, SplitAxis, tabOfPane } from '../model/session'
import { useBrowserStore } from '../store/browserStore'
import { useSessionStore } from '../store/sessionStore'
import { paneUrlQuarantined } from '../sync/syncQuarantine'
import { flagArgument, numberArgument, textArgument, type McpArguments } from './mcpArguments'
import { paneTarget, requireConsent, tabPlaceQuarantined, type McpCaller } from './mcpConsent'
import { requireCaller } from './mcpOrganize'
import { locationOf, placeOf, placesOf, requirePlace, requireSession, type PanePlace } from './mcpPanes'
import { localIsoTime } from './mcpTime'

enum Placement {
  Right = 'right',
  Down = 'down',
  Tab = 'tab',
}

const NAVIGATION_TIMEOUT_MS = 40_000
const CAPTURE_TIMEOUT_MS = 40_000
const START_TIMEOUT_MS = 15_000
const START_POLL_MS = 100
const DEFAULT_LIMIT = 50
const BROWSER_ACTION = 'Piloter le navigateur d’un onglet qui contient du contenu reçu d’un autre PC'
const OPEN_ACTION = 'Ouvrir un navigateur depuis un onglet qui contient du contenu reçu d’un autre PC'
const RECEIVED_ADDRESS = 'Ce pane navigateur porte une adresse reçue d’un autre PC, non validée : action refusée.'

const lastBrowserOf = new Map<string, string>()

const withLocalTimes = <T extends { at: string }>(found: BrowserEntries<T>): BrowserEntries<T> => ({ ...found, entries: found.entries.map((entry) => ({ ...entry, at: localIsoTime(entry.at) })) })

const viewportOf = (value: string | undefined): BrowserViewport | undefined => (value === BrowserViewport.Mobile || value === BrowserViewport.Desktop ? value : undefined)

const remember = (caller: string | undefined, place: PanePlace): PanePlace => {
  if (caller) {
    lastBrowserOf.set(caller, place.pane.id)
  }
  return place
}

const browserPlace = (paneId: string | undefined, caller: McpCaller): PanePlace => {
  if (paneId) {
    const place = requirePlace(paneId)
    if (!isBrowserPane(place.pane)) {
      throw new Error(`Le pane ${paneId} (${locationOf(place, caller.quarantine)}) est un terminal, pas un navigateur : les panes navigateur portent kind: "browser" dans tily_layout.`)
    }
    return remember(caller.pane, place)
  }
  const session = requireSession()
  const browsers = placesOf(session).filter((place) => isBrowserPane(place.pane))
  const callerTab = placeOf(session, caller.pane)?.tab.id
  const inCallerTab = browsers.filter((place) => place.tab.id === callerTab)
  const lastUsed = browsers.find((place) => caller.pane && place.pane.id === lastBrowserOf.get(caller.pane))
  const target = lastUsed ?? browsers.filter((place) => caller.owned.panes.includes(place.pane.id)).at(-1) ?? (inCallerTab.length === 1 ? inCallerTab[0] : undefined) ?? (browsers.length === 1 ? browsers[0] : undefined)
  if (target) {
    return target
  }
  throw new Error(browsers.length === 0 ? 'Aucun pane navigateur dans Tily : ouvrez-en un avec tily_browser_open.' : 'Plusieurs panes navigateur : indiquez pane (identifiants dans tily_layout, kind: "browser").')
}

const waitForStart = async (paneId: string): Promise<void> => {
  const deadline = Date.now() + START_TIMEOUT_MS
  while (!useBrowserStore.getState().states[paneId]) {
    if (Date.now() > deadline) {
      throw new Error('Le navigateur n’a pas démarré à temps : réessayez dans un instant.')
    }
    await new Promise((resolve) => setTimeout(resolve, START_POLL_MS))
  }
}

export const startedBrowser = async (values: McpArguments, caller: McpCaller): Promise<PanePlace> => {
  const place = browserPlace(textArgument(values, 'pane'), caller)
  if (paneUrlQuarantined(place.pane.id, caller.quarantine)) {
    throw new Error(RECEIVED_ADDRESS)
  }
  if (!isBrowserStarted(place.pane.id)) {
    throw new Error(`Le pane navigateur ${place.pane.id} (${locationOf(place, caller.quarantine)}) n’a pas démarré : il n’a jamais été affiché depuis le lancement de Tily. Affichez-le avec tily_focus.`)
  }
  if (tabPlaceQuarantined(place.workspace, place.tab, caller)) {
    await requireConsent({ caller: caller.pane, action: BROWSER_ACTION, target: paneTarget(place, caller) })
  }
  await waitForStart(place.pane.id)
  return place
}

export const describe = (place: PanePlace, caller: McpCaller) => ({ pane: place.pane.id, location: locationOf(place, caller.quarantine) })

export const openBrowserPane = async (values: McpArguments, caller: McpCaller) => {
  const owner = requireCaller(caller.pane)
  const source = requirePlace(textArgument(values, 'pane') ?? caller.pane)
  const placement = (textArgument(values, 'placement') as Placement | undefined) ?? Placement.Right
  const viewport = viewportOf(textArgument(values, 'viewport')) ?? BrowserViewport.Desktop
  const focus = flagArgument(values, 'focus')
  const url = textArgument(values, 'url') ?? BLANK_PAGE
  if (tabPlaceQuarantined(source.workspace, source.tab, caller)) {
    await requireConsent({ caller: caller.pane, action: OPEN_ACTION, target: paneTarget(source, caller), detail: url === BLANK_PAGE ? undefined : url })
  }
  const pane = createOwnedBrowserPane(source.pane.path, source.pane.shell, BLANK_PAGE, viewport, owner)
  useSessionStore.getState().change((draft) => {
    const workspace = draft.workspaces.find((candidate) => candidate.id === source.workspace.id)
    const tab = workspace?.tabs.find((candidate) => candidate.id === source.tab.id)
    if (!workspace || !tab) {
      return
    }
    if (placement === Placement.Tab) {
      const created = { ...tabOfPane(pane), owner }
      workspace.tabs.push(created)
      workspace.active = created.id
    } else {
      tab.tree = splitLeaf(tab.tree, source.pane.id, placement === Placement.Down ? SplitAxis.Vertical : SplitAxis.Horizontal, pane)
      workspace.active = tab.id
      if (focus) {
        tab.active = pane.id
      }
    }
    draft.active = workspace.id
  })
  await waitForStart(pane.id)
  const navigation = url === BLANK_PAGE ? undefined : await requestBrowser<BrowserNavigation>({ type: 'browser.navigate', pane: pane.id, url }, NAVIGATION_TIMEOUT_MS)
  const place = remember(caller.pane, requirePlace(pane.id))
  return {
    ...describe(place, caller),
    ...(placement === Placement.Tab ? { tab: place.tab.id } : {}),
    placement,
    viewport,
    navigation,
    message: `Navigateur ouvert dans « ${locationOf(place, caller.quarantine)} »${navigation ? ` : ${navigation.title || navigation.url}` : ' sur une page vide'}.`,
  }
}

export const navigateBrowserPane = async (values: McpArguments, caller: McpCaller) => {
  const place = await startedBrowser(values, caller)
  const url = textArgument(values, 'url')
  if (!url) {
    throw new Error('Indiquez l’adresse à charger.')
  }
  return { ...describe(place, caller), ...(await requestBrowser<BrowserNavigation>({ type: 'browser.navigate', pane: place.pane.id, url }, NAVIGATION_TIMEOUT_MS)) }
}

export const reloadBrowserPane = async (values: McpArguments, caller: McpCaller) => {
  const place = await startedBrowser(values, caller)
  return { ...describe(place, caller), ...(await requestBrowser<BrowserNavigation>({ type: 'browser.reload', pane: place.pane.id }, NAVIGATION_TIMEOUT_MS)) }
}

export const resizeBrowserPane = async (values: McpArguments, caller: McpCaller) => {
  const place = await startedBrowser(values, caller)
  const viewport = viewportOf(textArgument(values, 'viewport'))
  if (!viewport) {
    throw new Error('Indiquez la largeur : desktop ou mobile.')
  }
  useSessionStore.getState().setPaneViewport(place.pane.id, viewport)
  const state = await requestBrowser<BrowserState>({ type: 'browser.viewport', pane: place.pane.id, viewport })
  return { ...describe(place, caller), viewport: state.viewport, url: state.url, title: state.title }
}

export const browserConsole = async (values: McpArguments, caller: McpCaller) => {
  const place = await startedBrowser(values, caller)
  const level = (textArgument(values, 'level') ?? 'log') as BrowserLogLevel
  const entries = await requestBrowser<BrowserEntries<BrowserConsoleEntry>>({
    type: 'browser.console',
    pane: place.pane.id,
    level,
    sinceLoad: flagArgument(values, 'sinceLoad'),
    limit: numberArgument(values, 'limit') ?? DEFAULT_LIMIT,
  })
  return { ...describe(place, caller), url: useBrowserStore.getState().states[place.pane.id]?.url, ...withLocalTimes(entries) }
}

export const browserNetwork = async (values: McpArguments, caller: McpCaller) => {
  const place = await startedBrowser(values, caller)
  const entries = await requestBrowser<BrowserEntries<BrowserNetworkEntry>>({
    type: 'browser.network',
    pane: place.pane.id,
    failedOnly: flagArgument(values, 'failedOnly'),
    sinceLoad: flagArgument(values, 'sinceLoad'),
    limit: numberArgument(values, 'limit') ?? DEFAULT_LIMIT,
  })
  return { ...describe(place, caller), url: useBrowserStore.getState().states[place.pane.id]?.url, ...withLocalTimes(entries) }
}

export const browserScreenshot = async (values: McpArguments, caller: McpCaller) => {
  const place = await startedBrowser(values, caller)
  const viewport = viewportOf(textArgument(values, 'viewport')) ?? place.pane.viewport ?? BrowserViewport.Desktop
  const capture = await requestBrowser<BrowserCapture>({ type: 'browser.screenshot', pane: place.pane.id, viewport, fullPage: flagArgument(values, 'fullPage') }, CAPTURE_TIMEOUT_MS)
  return { ...describe(place, caller), ...capture }
}
