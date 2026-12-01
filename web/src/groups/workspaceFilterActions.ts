import { focusActivePane } from '../explorer/fileExplorerActions'
import { filterWorkspaceTree, firstFilterTarget, isFilterActive } from '../model/workspaceFilter'
import { useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { useUiStore } from '../store/uiStore'

const FILTER_FIELD_SELECTOR = '[data-workspace-filter]'

export const focusWorkspaceFilter = (): void => {
  const field = document.querySelector<HTMLInputElement>(FILTER_FIELD_SELECTOR)
  if (field) {
    field.focus()
    field.setSelectionRange(field.value.length, field.value.length)
  }
}

const showFilter = (text: string): void => {
  const { session, toggleSidebar } = useSessionStore.getState()
  if (session?.sidebarCollapsed) {
    toggleSidebar()
  }
  useUiStore.getState().setWorkspaceFilter(text)
  requestAnimationFrame(focusWorkspaceFilter)
}

export const openWorkspaceFilter = (): void => showFilter(useUiStore.getState().workspaceFilter ?? '')

export const typeInWorkspaceFilter = (character: string): void => showFilter(`${useUiStore.getState().workspaceFilter ?? ''}${character}`)

export const changeWorkspaceFilter = (text: string): void => useUiStore.getState().setWorkspaceFilter(text)

export const closeWorkspaceFilter = (): void => useUiStore.getState().setWorkspaceFilter(null)

export const runFirstFilterResult = (): void => {
  const { session, selectWorkspace, selectTab } = useSessionStore.getState()
  const text = useUiStore.getState().workspaceFilter
  if (!session || !isFilterActive(text)) {
    return
  }
  const target = firstFilterTarget(session, filterWorkspaceTree(session, text, useHostStore.getState().contexts))
  if (!target) {
    return
  }
  selectWorkspace(target.workspaceId)
  if (target.tabId) {
    selectTab(target.tabId)
  }
  useUiStore.getState().setWorkspaceFilter(null)
  requestAnimationFrame(focusActivePane)
}
