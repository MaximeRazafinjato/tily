import { bridge } from '../bridge/bridge'
import type { McpOwned } from '../bridge/mcpMessages'
import { panesOf, type Tab, type Workspace } from '../model/session'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useMcpConsentStore, type McpConsentRequest } from '../store/mcpConsentStore'
import { EMPTY_SYNC_QUARANTINE, tabQuarantined, type SyncQuarantine } from '../sync/syncQuarantine'
import { locationOf, placeOf, requireSession, type PanePlace } from './mcpPanes'

const CONSENT_TIMEOUT_MS = 120_000
const NOTHING_OWNED: McpOwned = { panes: [], tabs: [] }
const INVISIBLE_CHARACTER = /[\p{Cc}\p{Cf}\p{Zl}\p{Zp}\uD800-\uDFFF]/gu
const TAB_CHARACTER = '\t'
const VISIBLE_TAB = '→'
const LINE_BREAK = '\n'

export enum ConsentAnswer {
  Allowed = 'allowed',
  Refused = 'refused',
  Expired = 'expired',
}

export enum ConsentOrigin {
  Claude = 'claude',
  User = 'user',
  Received = 'received',
}

export enum ConsentTargetKind {
  Pane = 'pane',
  Tab = 'tab',
}

export interface ConsentTarget {
  kind: ConsentTargetKind
  workspace: string
  tab: string
  path?: string
  origin: ConsentOrigin
  agentLocation: string
}

export interface ConsentDemand {
  caller: string | undefined
  action: string
  target: ConsentTarget
  detail?: string
}

export interface McpCaller {
  pane: string | undefined
  owned: McpOwned
  quarantine: SyncQuarantine
}

const answers = new Map<number, (answer: ConsentAnswer) => void>()
let nextId = 1

export const callerOf = (request: { pane?: string; owned?: McpOwned; quarantine?: SyncQuarantine }): McpCaller => ({
  pane: request.pane,
  owned: request.owned ?? NOTHING_OWNED,
  quarantine: request.quarantine ?? EMPTY_SYNC_QUARANTINE,
})

export const tabPlaceQuarantined = (workspace: Workspace, tab: Tab, caller: McpCaller): boolean => tabQuarantined(tab, workspace, workspace.group, caller.quarantine)

export const ownsPane = (caller: McpCaller, place: PanePlace): boolean => caller.owned.panes.includes(place.pane.id) && !tabPlaceQuarantined(place.workspace, place.tab, caller)

export const ownsTab = (caller: McpCaller, workspace: Workspace, tab: Tab): boolean =>
  caller.owned.tabs.includes(tab.id) && panesOf(tab.tree).every((pane) => caller.owned.panes.includes(pane.id)) && !tabPlaceQuarantined(workspace, tab, caller)

const originOf = (received: boolean, createdByClaude: boolean): ConsentOrigin => {
  if (received) {
    return ConsentOrigin.Received
  }
  return createdByClaude ? ConsentOrigin.Claude : ConsentOrigin.User
}

export const paneTarget = (place: PanePlace, caller: McpCaller): ConsentTarget => ({
  kind: ConsentTargetKind.Pane,
  workspace: place.workspace.name,
  tab: place.tab.name,
  path: place.pane.path,
  origin: originOf(tabPlaceQuarantined(place.workspace, place.tab, caller), caller.owned.panes.includes(place.pane.id) || Boolean(place.pane.owner)),
  agentLocation: locationOf(place, caller.quarantine),
})

export const tabTarget = (workspace: Workspace, tab: Tab, caller: McpCaller): ConsentTarget => ({
  kind: ConsentTargetKind.Tab,
  workspace: workspace.name,
  tab: tab.name,
  origin: originOf(tabPlaceQuarantined(workspace, tab, caller), caller.owned.tabs.includes(tab.id) || Boolean(tab.owner)),
  agentLocation: locationOf({ workspace, tab }, caller.quarantine),
})

const targetLabel = (target: ConsentTarget): string => `${target.kind === ConsentTargetKind.Pane ? 'pane' : 'onglet'} « ${target.agentLocation} »`

const codePointLabel = (character: string): string => `⟨U+${(character.codePointAt(0) ?? 0).toString(16).toUpperCase().padStart(4, '0')}⟩`

export const visibleText = (text: string): string => text.replace(INVISIBLE_CHARACTER, (character) => (character === TAB_CHARACTER ? VISIBLE_TAB : codePointLabel(character)))

const visibleLines = (text: string): string => text.split(LINE_BREAK).map(visibleText).join(LINE_BREAK)

export const agentLabel = (caller: string | undefined): string => {
  const place = placeOf(requireSession(), caller)
  return place ? `Claude Code dans « ${place.workspace.name} › ${place.tab.name} »` : 'Claude Code'
}

const sentence = (action: string): string => action.charAt(0).toLowerCase() + action.slice(1)

export const answerConsent = (id: number, answer: ConsentAnswer): void => {
  const resolve = answers.get(id)
  answers.delete(id)
  useMcpConsentStore.getState().remove(id)
  resolve?.(answer)
}

const ask = (request: Omit<McpConsentRequest, 'id'>): Promise<ConsentAnswer> =>
  new Promise((resolve) => {
    const id = nextId++
    const timer = setTimeout(() => answerConsent(id, ConsentAnswer.Expired), CONSENT_TIMEOUT_MS)
    answers.set(id, (answer) => {
      clearTimeout(timer)
      resolve(answer)
    })
    useMcpConsentStore.getState().push({ ...request, id })
    bridge.send({ type: 'attention.flash' })
    useHostStore.getState().setStatus(`${request.agent} demande votre accord : ${sentence(request.action)}.`, StatusLevel.Warning)
  })

export const requireConsent = async (demand: ConsentDemand): Promise<void> => {
  const { caller, action, target, detail } = demand
  const answer = await ask({
    agent: visibleText(agentLabel(caller)),
    action,
    workspace: visibleText(target.workspace),
    tab: visibleText(target.tab),
    path: target.path === undefined ? undefined : visibleText(target.path),
    origin: target.origin,
    detail: detail === undefined ? undefined : visibleLines(detail),
  })
  const described = `${sentence(action)} (${targetLabel(target)})`
  if (answer === ConsentAnswer.Refused) {
    throw new Error(`L’utilisateur a refusé dans Tily : ${described}. Ne réessayez pas sans le lui demander.`)
  }
  if (answer === ConsentAnswer.Expired) {
    useHostStore.getState().setStatus(`Demande de Claude Code refusée faute de réponse en 2 minutes : ${sentence(action)}.`, StatusLevel.Warning)
    throw new Error(`Pas de réponse de l’utilisateur dans Tily en 2 minutes : ${described} n’a pas été fait.`)
  }
}
