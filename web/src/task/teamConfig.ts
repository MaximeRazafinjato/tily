import { bridge } from '../bridge/bridge'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'

const REPLY_TIMEOUT_MS = 10_000

export interface TeamConfig {
  tasks: { branch?: string | null; base?: string | null; planFirst?: boolean | null; reviewers: string[] }
  worktrees: { install?: string | null; replicateDatabase?: boolean | null; afterCreate: string[] }
}

export interface TeamConfigRead {
  file: string
  exists: boolean
  config: TeamConfig
  error?: string | null
}

export const loadTeamConfig = (repository: string): Promise<TeamConfigRead> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('Tily n’a pas lu la configuration d’équipe à temps.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type === 'team.config') {
        clearTimeout(timer)
        stop()
        resolve((message as { team: TeamConfigRead }).team)
      }
    })
    bridge.send({ type: 'team.config', request, path: repository })
  })
