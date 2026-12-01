import { workspacePath } from '../appearance/appearanceActions'
import type { Workspace } from '../model/session'
import { findGroup } from '../model/workspaceGroups'
import { projectKey, useAppearanceStore } from '../store/appearanceStore'
import { useSessionStore } from '../store/sessionStore'

export const useWorkspaceHighlight = (workspace: Workspace): string | undefined => {
  const projectColor = useAppearanceStore((store) => store.projects[projectKey(workspacePath(workspace))]?.color)
  const groupColor = useSessionStore((store) => (store.session ? findGroup(store.session, workspace.group)?.color : undefined))
  return workspace.color ?? groupColor ?? projectColor
}
