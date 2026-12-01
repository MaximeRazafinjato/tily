import { create } from 'zustand'
import type { ContextPiece } from '../claude/claudeContext'

export interface ClaudeSendRequest {
  originPaneId: string | null
  pieces: ContextPiece[]
  recipientId: string | null
  message: string
}

interface ClaudeSendState {
  request: ClaudeSendRequest | null
  open: (request: ClaudeSendRequest) => void
  close: () => void
  chooseRecipient: (paneId: string) => void
  addPiece: (piece: ContextPiece) => void
  removePiece: (pieceId: string) => void
  setMessage: (message: string) => void
}

export const useClaudeSendStore = create<ClaudeSendState>()((set) => ({
  request: null,
  open: (request) => set({ request }),
  close: () => set({ request: null }),
  chooseRecipient: (paneId) => set((state) => (state.request ? { request: { ...state.request, recipientId: paneId } } : state)),
  addPiece: (piece) => set((state) => (state.request ? { request: { ...state.request, pieces: [...state.request.pieces, piece] } } : state)),
  removePiece: (pieceId) => set((state) => (state.request ? { request: { ...state.request, pieces: state.request.pieces.filter((piece) => piece.id !== pieceId) } } : state)),
  setMessage: (message) => set((state) => (state.request ? { request: { ...state.request, message } } : state)),
}))

export const claudeSendOpen = (): boolean => useClaudeSendStore.getState().request !== null
