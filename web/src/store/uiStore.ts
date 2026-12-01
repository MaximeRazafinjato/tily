import { create } from 'zustand'
import { SettingsSection } from '../components/settingsSections'
import type { PaneEdge } from '../model/session'
import type { DropLine } from '../bridge/windowMessages'

export enum RenameOrigin {
  Header = 'header',
  Panel = 'panel',
  TabBar = 'tabBar',
}

export interface TabDropTarget {
  workspaceId: string
  beforeTabId?: string
}

export interface PaneDropTarget {
  paneId: string
  edge: PaneEdge
}

export interface WorkspaceDropTarget {
  beforeWorkspaceId?: string
  groupId?: string
  line?: DropLine
}

export interface PaneActivityView {
  paneId: string
  label: string
  processes: string[]
}

export interface CloseConfirmation {
  title: string
  panes: PaneActivityView[]
  detachedTabs: string[]
  confirmLabel?: string
}

interface UiState {
  renamingWorkspaceId: string | null
  renameOrigin: RenameOrigin
  renamingTabId: string | null
  tabRenameOrigin: RenameOrigin
  renamingGroupId: string | null
  groupNoteRequest: string | null
  draggingTabId: string | null
  draggingPaneId: string | null
  tabDropTarget: TabDropTarget | null
  paneDropTarget: PaneDropTarget | null
  springWorkspaceIds: string[]
  draggingWorkspaceId: string | null
  draggingGroupId: string | null
  workspaceDropTarget: WorkspaceDropTarget | null
  paletteOpen: boolean
  openPalette: () => void
  closePalette: () => void
  projectPickerOpen: boolean
  openProjectPicker: () => void
  closeProjectPicker: () => void
  settingsOpen: boolean
  settingsSection: SettingsSection
  openSettings: (section?: SettingsSection) => void
  closeSettings: () => void
  closeConfirmation: CloseConfirmation | null
  showCloseConfirmation: (confirmation: CloseConfirmation) => void
  hideCloseConfirmation: () => void
  startRenamingTab: (tabId: string, origin?: RenameOrigin) => void
  stopRenamingTab: () => void
  startRenamingWorkspace: (workspaceId: string, origin: RenameOrigin) => void
  stopRenamingWorkspace: () => void
  startRenamingGroup: (groupId: string) => void
  stopRenamingGroup: () => void
  requestGroupNote: (groupId: string | null) => void
  startDraggingTab: (tabId: string) => void
  setTabDropTarget: (target: TabDropTarget | null) => void
  setPaneDropTarget: (target: PaneDropTarget | null) => void
  openSpringWorkspace: (workspaceId: string) => void
  stopDraggingTab: () => void
  startDraggingPane: (paneId: string) => void
  stopDraggingPane: () => void
  startDraggingWorkspace: (workspaceId: string) => void
  setWorkspaceDropTarget: (target: WorkspaceDropTarget | null) => void
  stopDraggingWorkspace: () => void
  startDraggingGroup: (groupId: string) => void
  stopDraggingGroup: () => void
  workspaceFilter: string | null
  setWorkspaceFilter: (text: string | null) => void
  zoomedPaneId: string | null
  togglePaneZoom: (paneId: string) => void
  clearPaneZoom: () => void
}

export const useUiStore = create<UiState>()((set) => ({
  renamingWorkspaceId: null,
  renameOrigin: RenameOrigin.Header,
  renamingTabId: null,
  tabRenameOrigin: RenameOrigin.TabBar,
  renamingGroupId: null,
  groupNoteRequest: null,
  draggingTabId: null,
  draggingPaneId: null,
  tabDropTarget: null,
  paneDropTarget: null,
  springWorkspaceIds: [],
  draggingWorkspaceId: null,
  draggingGroupId: null,
  workspaceDropTarget: null,
  paletteOpen: false,
  openPalette: () => set({ paletteOpen: true, projectPickerOpen: false, settingsOpen: false }),
  closePalette: () => set({ paletteOpen: false }),
  projectPickerOpen: false,
  openProjectPicker: () => set({ projectPickerOpen: true, paletteOpen: false, settingsOpen: false }),
  closeProjectPicker: () => set({ projectPickerOpen: false }),
  settingsOpen: false,
  settingsSection: SettingsSection.Shells,
  openSettings: (settingsSection = SettingsSection.Shells) => set({ settingsOpen: true, settingsSection, paletteOpen: false, projectPickerOpen: false }),
  closeSettings: () => set({ settingsOpen: false }),
  closeConfirmation: null,
  showCloseConfirmation: (closeConfirmation) => set({ closeConfirmation }),
  hideCloseConfirmation: () => set({ closeConfirmation: null }),
  startRenamingTab: (renamingTabId, tabRenameOrigin = RenameOrigin.TabBar) => set({ renamingTabId, tabRenameOrigin }),
  stopRenamingTab: () => set({ renamingTabId: null }),
  startRenamingWorkspace: (renamingWorkspaceId, renameOrigin) => set({ renamingWorkspaceId, renameOrigin }),
  stopRenamingWorkspace: () => set({ renamingWorkspaceId: null }),
  startRenamingGroup: (renamingGroupId) => set({ renamingGroupId }),
  stopRenamingGroup: () => set({ renamingGroupId: null }),
  requestGroupNote: (groupNoteRequest) => set({ groupNoteRequest }),
  startDraggingTab: (draggingTabId) => set({ draggingTabId, tabDropTarget: null, paneDropTarget: null, springWorkspaceIds: [] }),
  setTabDropTarget: (tabDropTarget) => set({ tabDropTarget }),
  setPaneDropTarget: (paneDropTarget) => set({ paneDropTarget }),
  openSpringWorkspace: (workspaceId) =>
    set((state) => (state.springWorkspaceIds.includes(workspaceId) ? state : { springWorkspaceIds: [...state.springWorkspaceIds, workspaceId] })),
  stopDraggingTab: () => set({ draggingTabId: null, tabDropTarget: null, paneDropTarget: null, springWorkspaceIds: [] }),
  startDraggingPane: (draggingPaneId) => set({ draggingPaneId, tabDropTarget: null, paneDropTarget: null, springWorkspaceIds: [] }),
  stopDraggingPane: () => set({ draggingPaneId: null, tabDropTarget: null, paneDropTarget: null, springWorkspaceIds: [] }),
  startDraggingWorkspace: (draggingWorkspaceId) => set({ draggingWorkspaceId, workspaceDropTarget: null }),
  setWorkspaceDropTarget: (workspaceDropTarget) => set({ workspaceDropTarget }),
  stopDraggingWorkspace: () => set({ draggingWorkspaceId: null, workspaceDropTarget: null }),
  startDraggingGroup: (draggingGroupId) => set({ draggingGroupId, workspaceDropTarget: null }),
  stopDraggingGroup: () => set({ draggingGroupId: null, workspaceDropTarget: null }),
  workspaceFilter: null,
  setWorkspaceFilter: (workspaceFilter) => set({ workspaceFilter }),
  zoomedPaneId: null,
  togglePaneZoom: (paneId) => set((state) => ({ zoomedPaneId: state.zoomedPaneId === paneId ? null : paneId })),
  clearPaneZoom: () => set({ zoomedPaneId: null }),
}))
