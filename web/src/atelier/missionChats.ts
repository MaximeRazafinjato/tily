import { permissionModeOf, startChat } from '../chat/chatActions'
import type { MissionAutonomy } from '../model/session'
import { markLaunching } from './missionLaunches'

export const startMissionChat = (paneId: string, folder: string, autonomy: MissionAutonomy, prompt?: string | null, sessionId?: string | null): void => {
  markLaunching(paneId)
  startChat(paneId, folder, permissionModeOf(autonomy, false), prompt ?? undefined, sessionId ?? undefined)
}
