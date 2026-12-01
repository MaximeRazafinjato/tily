import { workspaceTreeUnfolded } from '../model/workspaceTree'
import { useSessionStore } from '../store/sessionStore'
import { setWorkspaceTreeFoldedIn, sortWorkspaceTreeIn } from '../store/workspaceTree'

export const sortWorkspaceTree = (): void => useSessionStore.getState().change(sortWorkspaceTreeIn)

export const toggleWorkspaceTreeFolding = (): void => {
  const { session, change } = useSessionStore.getState()
  if (session) {
    const folded = workspaceTreeUnfolded(session)
    change((draft) => setWorkspaceTreeFoldedIn(draft, folded))
  }
}
