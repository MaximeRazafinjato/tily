import { create } from 'zustand'
import { askForge } from '../bridge/askForge'
import { bridge } from '../bridge/bridge'
import type { ForgeCheck, ForgeCheckLog, ForgeChecks, MergeRequest } from '../bridge/forgeMessages'
import { boundedExtract, KeptLines, PieceKind } from '../claude/claudeContext'
import { sendExtractToClaudeFrom } from '../claude/claudeSendActions'
import { StatusLevel, useHostStore } from '../store/hostStore'

interface ChecksState {
  byKey: Record<string, ForgeChecks>
  setChecks: (key: string, checks: ForgeChecks) => void
}

export const useChecksStore = create<ChecksState>()((set) => ({
  byKey: {},
  setChecks: (key, checks) => set((state) => ({ byKey: { ...state.byKey, [key]: checks } })),
}))

export const checksKey = (path: string, number: number): string => `${path}#${number}`

export const loadTaskChecks = (path: string, number: number): Promise<ForgeChecks> =>
  askForge<{ checks: ForgeChecks }>('forge.checks', (request) => bridge.send({ type: 'forge.checks', request, path, number })).then((reply) => {
    useChecksStore.getState().setChecks(checksKey(path, number), reply.checks)
    return reply.checks
  })

export const sendCheckToClaude = async (paneId: string, path: string, mergeRequest: MergeRequest, check: ForgeCheck): Promise<void> => {
  try {
    const { log } = await askForge<{ log: ForgeCheckLog }>('forge.checkLog', (request) =>
      bridge.send({ type: 'forge.checkLog', request, path, id: check.job ?? undefined, name: check.name, url: check.url }),
    )
    sendExtractToClaudeFrom(paneId, {
      kind: PieceKind.CiJob,
      label: `Job « ${check.name} » en échec · CI de ${mergeRequest.reference}`,
      heading: `Le job « ${check.name} » de la CI de ${mergeRequest.reference} (${check.url}) est en échec. Fin de son journal :`,
      body: boundedExtract(log.log, KeptLines.Last),
    })
  } catch (error) {
    useHostStore.getState().setStatus((error as Error).message, StatusLevel.Error)
  }
}
