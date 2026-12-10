import { create } from 'zustand'
import type { BrowserDownload, BrowserState } from '../bridge/browserMessages'

interface BrowserStoreState {
  states: Record<string, BrowserState>
  snapshots: Record<string, string>
  failures: Record<string, string>
  editingUrl: string | null
  downloads: BrowserDownload[]
  setState: (state: BrowserState) => void
  setSnapshot: (paneId: string, image: string) => void
  clearSnapshot: (paneId: string) => void
  setFailure: (paneId: string, message: string) => void
  editUrl: (paneId: string | null) => void
  addDownload: (download: BrowserDownload) => void
  removeDownload: (id: string) => void
  forget: (paneId: string) => void
}

const without = <T>(values: Record<string, T>, paneId: string): Record<string, T> => {
  const { [paneId]: _removed, ...rest } = values
  return rest
}

export const useBrowserStore = create<BrowserStoreState>()((set) => ({
  states: {},
  snapshots: {},
  failures: {},
  editingUrl: null,
  downloads: [],
  setState: (state) => set((current) => ({ states: { ...current.states, [state.pane]: state }, failures: without(current.failures, state.pane) })),
  setSnapshot: (paneId, image) => set((current) => ({ snapshots: { ...current.snapshots, [paneId]: image } })),
  clearSnapshot: (paneId) => set((current) => (paneId in current.snapshots ? { snapshots: without(current.snapshots, paneId) } : current)),
  setFailure: (paneId, message) => set((current) => ({ failures: { ...current.failures, [paneId]: message } })),
  editUrl: (editingUrl) => set({ editingUrl }),
  addDownload: (download) => set((current) => ({ downloads: [...current.downloads, download] })),
  removeDownload: (id) => set((current) => ({ downloads: current.downloads.filter((download) => download.id !== id) })),
  forget: (paneId) =>
    set((current) => ({
      states: without(current.states, paneId),
      snapshots: without(current.snapshots, paneId),
      failures: without(current.failures, paneId),
      downloads: current.downloads.filter((download) => download.pane !== paneId),
    })),
}))

export const downloadConfirmationOpen = (): boolean => useBrowserStore.getState().downloads.length > 0
