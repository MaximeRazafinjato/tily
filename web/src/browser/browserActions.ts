import { bridge } from '../bridge/bridge'
import type { BrowserDownload, BrowserState } from '../bridge/browserMessages'
import { SyncReleaseKind } from '../bridge/syncMessages'
import { BLANK_PAGE, BrowserViewport } from '../model/browser'
import { activePane, activeTab, activeWorkspace, createBrowserPane, findPane, SplitAxis } from '../model/session'
import { useBrowserStore } from '../store/browserStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { useSyncStore } from '../store/syncStore'
import { releaseSyncQuarantine } from '../sync/syncActions'

export enum BrowserPlacement {
  Beside = 'beside',
  Below = 'below',
  Tab = 'tab',
}

const OPENED_STATUS = 'Navigateur ouvert : saisissez une adresse, par exemple localhost:5173.'
const NO_WORKSPACE_STATUS = 'Ouvrez d’abord un workspace pour y afficher un navigateur.'
const DOWNLOAD_EXPIRED_STATUS = 'Téléchargement annulé : aucune réponse dans les 2 minutes.'

export const openBrowser = (placement: BrowserPlacement, url = BLANK_PAGE): string | null => {
  const store = useSessionStore.getState()
  const workspace = store.session ? activeWorkspace(store.session) : undefined
  if (!workspace) {
    useHostStore.getState().setStatus(NO_WORKSPACE_STATUS)
    return null
  }
  const current = activePane(activeTab(workspace))
  const pane = createBrowserPane(current.path, current.shell, url)
  if (placement === BrowserPlacement.Tab) {
    store.newTabWithPane(pane)
  } else {
    store.insertPaneBeside(current.id, placement === BrowserPlacement.Below ? SplitAxis.Vertical : SplitAxis.Horizontal, pane)
  }
  if (url === BLANK_PAGE) {
    useBrowserStore.getState().editUrl(pane.id)
    useHostStore.getState().setStatus(OPENED_STATUS)
  }
  return pane.id
}

export const navigateBrowser = (paneId: string, address: string): void => bridge.send({ type: 'browser.navigate', pane: paneId, url: address })

export const goBack = (paneId: string): void => bridge.send({ type: 'browser.back', pane: paneId })

export const reloadBrowser = (paneId: string): void => bridge.send({ type: 'browser.reload', pane: paneId })

export const openDevTools = (paneId: string): void => bridge.send({ type: 'browser.devtools', pane: paneId })

export const setBrowserViewport = (paneId: string, viewport: BrowserViewport): void => {
  useSessionStore.getState().setPaneViewport(paneId, viewport)
  bridge.send({ type: 'browser.viewport', pane: paneId, viewport })
}

const awaitsPendingUrl = ({ pane, url }: BrowserState): boolean => url === BLANK_PAGE && pane in useSyncStore.getState().pendingUrls

export const receiveBrowserState = (state: BrowserState): void => {
  useBrowserStore.getState().setState(state)
  if (state.url && state.url !== BLANK_PAGE) {
    useSyncStore.getState().forgetPendingUrl(state.pane)
  }
  if (state.url && !awaitsPendingUrl(state)) {
    useSessionStore.getState().setBrowserPage(state.pane, state.url, state.title)
  }
}

export const openPendingBrowser = (paneId: string): void => {
  const store = useSyncStore.getState()
  if (!(paneId in store.pendingUrls)) {
    return
  }
  store.forgetPendingUrl(paneId)
  bridge.send({ type: 'browser.openPending', pane: paneId })
  releaseSyncQuarantine(SyncReleaseKind.PaneUrl, paneId)
}

export const receiveNewBrowserPane = (paneId: string, url: string): void => {
  const store = useSessionStore.getState()
  const source = store.session ? findPane(store.session, paneId) : undefined
  if (source) {
    store.insertPaneBeside(paneId, SplitAxis.Horizontal, createBrowserPane(source.path, source.shell, url, source.viewport))
  }
}

export const receiveBrowserFocused = (paneId: string): void => {
  const store = useSessionStore.getState()
  const workspace = store.session ? activeWorkspace(store.session) : undefined
  if (!workspace || activeTab(workspace).active !== paneId) {
    store.selectPane(paneId)
  }
}

export const receiveBrowserFailure = (paneId: string, message: string): void => {
  useBrowserStore.getState().setFailure(paneId, message)
  useHostStore.getState().setStatus(message, StatusLevel.Error)
}

export const receiveBrowserDownload = (download: BrowserDownload): void => useBrowserStore.getState().addDownload(download)

export const receiveBrowserDownloadBlocked = (name: string): void =>
  useHostStore.getState().setStatus(`Téléchargement bloqué : « ${name} » est un type de fichier qui peut exécuter du code.`, StatusLevel.Warning)

export const receiveBrowserDownloadExpired = (id: string): void => {
  const store = useBrowserStore.getState()
  if (store.downloads.some((download) => download.id === id)) {
    store.removeDownload(id)
    useHostStore.getState().setStatus(DOWNLOAD_EXPIRED_STATUS, StatusLevel.Warning)
  }
}

export const answerBrowserDownload = (download: BrowserDownload, confirmed: boolean): void => {
  useBrowserStore.getState().removeDownload(download.id)
  bridge.send({ type: 'browser.downloadAnswer', pane: download.pane, id: download.id, confirmed })
  useHostStore.getState().setStatus(confirmed ? `Téléchargement lancé : « ${download.name} ».` : `Téléchargement annulé : « ${download.name} ».`)
}
