import { create } from 'zustand'
import { askForge } from '../bridge/askForge'
import { bridge } from '../bridge/bridge'
import type { ForgeDiscussion, MergeRequest } from '../bridge/forgeMessages'
import { boundedExtract, KeptLines, PieceKind } from '../claude/claudeContext'
import { sendExtractToClaudeFrom } from '../claude/claudeSendActions'

interface DiscussionsState {
  byKey: Record<string, ForgeDiscussion[]>
  setDiscussions: (key: string, discussions: ForgeDiscussion[]) => void
}

export const useDiscussionsStore = create<DiscussionsState>()((set) => ({
  byKey: {},
  setDiscussions: (key, discussions) => set((state) => ({ byKey: { ...state.byKey, [key]: discussions } })),
}))

export const discussionsKey = (path: string, number: number): string => `${path}#${number}`

export const loadTaskDiscussions = (path: string, number: number): Promise<ForgeDiscussion[]> =>
  askForge<{ discussions: ForgeDiscussion[] }>('forge.discussions', (request) => bridge.send({ type: 'forge.discussions', request, path, number })).then((reply) => {
    useDiscussionsStore.getState().setDiscussions(discussionsKey(path, number), reply.discussions)
    return reply.discussions
  })

export const replyToDiscussion = async (path: string, number: number, id: string, body: string): Promise<void> => {
  await askForge('forge.replied', (request) => bridge.send({ type: 'forge.reply', request, path, number, id, body }))
  await loadTaskDiscussions(path, number)
}

export const resolveDiscussion = async (path: string, number: number, id: string): Promise<void> => {
  await askForge('forge.resolved', (request) => bridge.send({ type: 'forge.resolve', request, path, number, id }))
  await loadTaskDiscussions(path, number)
}

export const placeOf = (discussion: ForgeDiscussion): string =>
  discussion.path ? `${discussion.path}${discussion.line ? `:${discussion.line}` : ''}` : 'la MR'

export const sendDiscussionToClaude = (paneId: string, mergeRequest: Pick<MergeRequest, 'reference'>, discussion: ForgeDiscussion): void => {
  const author = discussion.notes[0]?.author || 'un collègue'
  sendExtractToClaudeFrom(paneId, {
    kind: PieceKind.Discussion,
    label: `Discussion de ${author} · ${placeOf(discussion)}`,
    heading: `Discussion ouverte de ${author} sur ${placeOf(discussion)} dans ${mergeRequest.reference}${discussion.url ? ` (${discussion.url})` : ''} :`,
    body: boundedExtract(discussion.notes.map((note) => `${note.author || 'anonyme'} : ${note.body}`).join('\n\n'), KeptLines.First),
  })
}
