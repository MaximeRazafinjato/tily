import { bridge } from './bridge'
import type { HostMessageType } from './messages'
import { dispatchReply } from './requestListeners'

const REPLY_TYPES: HostMessageType[] = [
  'window.transferred',
  'terminal.held',
  'forge.issues',
  'search.results',
  'search.failed',
  'lines.read',
  'lines.failed',
  'forge.checks',
  'forge.discussions',
  'forge.replied',
  'forge.resolved',
  'forge.checkLog',
  'forge.autoMerge',
  'forge.autoMergeSet',
  'forge.issueClosed',
  'forge.reviewPublished',
  'review.publication',
  'worktrees.listed',
  'review.reviewer',
  'review.status',
  'atelier.created',
  'atelier.agentCreated',
  'atelier.rooted',
  'atelier.templates',
  'atelier.plan',
  'atelier.trialRan',
  'atelier.failed',
  'atelier.resumed',
  'atelier.trusted',
  'atelier.bypassPrompt',
  'atelier.bypassPromptSkipped',
  'atelier.reran',
  'atelier.claudeResumed',
  'capture.taken',
  'capture.saved',
  'capture.read',
  'capture.failed',
  'turns.listed',
  'turns.failed',
  'browser.reply',
]

export const routeReplies = (): (() => void)[] =>
  REPLY_TYPES.map((type) => bridge.on(type, (message) => dispatchReply(message.type, (message as { request?: number }).request, message)))
