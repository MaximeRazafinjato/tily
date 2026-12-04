import { askForge } from '../bridge/askForge'
import { bridge } from '../bridge/bridge'
import type { ForgeAutoMerge } from '../bridge/forgeMessages'
import { requestBranchMergeRequests } from '../forge/mergeRequestActions'

export const loadAutoMerge = (path: string, number: number): Promise<ForgeAutoMerge> =>
  askForge<{ autoMerge: ForgeAutoMerge }>('forge.autoMerge', (request) => bridge.send({ type: 'forge.autoMerge', request, path, number })).then((reply) => reply.autoMerge)

export const changeAutoMerge = async (path: string, branch: string, number: number, enabled: boolean): Promise<ForgeAutoMerge> => {
  const reply = await askForge<{ autoMerge: ForgeAutoMerge }>('forge.autoMergeSet', (request) => bridge.send({ type: 'forge.setAutoMerge', request, path, number, enabled }))
  requestBranchMergeRequests(path, branch, true, true)
  return reply.autoMerge
}
