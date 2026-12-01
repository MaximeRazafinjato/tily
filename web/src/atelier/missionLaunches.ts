import type { PaneAgent } from '../bridge/messages'
import { missionPanes } from '../model/missions'
import type { Workspace } from '../model/session'

const LAUNCH_GRACE_MS = 60_000

const launchedAt = new Map<string, number>()

export const markLaunching = (paneId: string): void => {
  launchedAt.set(paneId, Date.now())
}

export const forgetLaunch = (paneId: string): void => {
  launchedAt.delete(paneId)
}

const paneRunsClaude = (paneId: string, agents: Record<string, PaneAgent>, now: number): boolean =>
  agents[paneId] !== undefined || now - (launchedAt.get(paneId) ?? 0) < LAUNCH_GRACE_MS

export const missionRunning = (mission: Workspace, agents: Record<string, PaneAgent>, now: number): boolean =>
  missionPanes(mission).some((pane) => paneRunsClaude(pane.id, agents, now))
