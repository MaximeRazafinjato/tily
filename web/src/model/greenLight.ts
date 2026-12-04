import { ForgeCheckState, MergeRequestReview, MergeRequestState, type ForgeChecks, type ForgeDiscussion, type MergeRequest } from '../bridge/forgeMessages'
import type { ReviewStatus } from '../bridge/reviewMessages'
import type { TaskStep } from './session'

export enum LightState {
  Ok = 'ok',
  Wait = 'wait',
  Ko = 'ko',
}

export enum LightKey {
  Steps = 'steps',
  Review = 'review',
  MergeRequest = 'mergeRequest',
  Ci = 'ci',
  Approval = 'approval',
  Discussions = 'discussions',
}

export interface LightItem {
  key: LightKey
  label: string
  state: LightState
}

const plural = (count: number, one: string, many: string): string => `${count} ${count > 1 ? many : one}`

const reviewItem = (review: ReviewStatus | null): LightItem => {
  const item = (state: LightState, label: string): LightItem => ({ key: LightKey.Review, state, label })
  if (!review) {
    return item(LightState.Wait, 'Revue : lecture…')
  }
  if (review.files === 0) {
    return item(LightState.Ok, 'Rien à relire')
  }
  if (review.seen < review.files) {
    return item(LightState.Wait, `Revue ${review.seen}/${review.files} fichiers vus`)
  }
  if (review.suggestions > 0) {
    return item(LightState.Wait, plural(review.suggestions, 'suggestion du relecteur', 'suggestions du relecteur'))
  }
  if (review.drafts > 0) {
    return item(LightState.Wait, plural(review.drafts, 'remarque à envoyer', 'remarques à envoyer'))
  }
  return review.sent > 0 ? item(LightState.Wait, plural(review.sent, 'remarque chez Claude', 'remarques chez Claude')) : item(LightState.Ok, 'Revue faite')
}

const ciItem = (checks: ForgeChecks | null): LightItem => {
  const item = (state: LightState, label: string): LightItem => ({ key: LightKey.Ci, state, label })
  if (!checks) {
    return item(LightState.Wait, 'CI : lecture…')
  }
  const failed = checks.checks.filter((check) => check.state === ForgeCheckState.Failure)
  if (failed.length > 0) {
    return item(LightState.Ko, `CI · ${failed.map((check) => check.name).join(', ')}`)
  }
  if (checks.overall === ForgeCheckState.Pending) {
    return item(LightState.Wait, 'CI en cours')
  }
  return item(LightState.Ok, checks.checks.length === 0 ? 'Pas de CI' : 'CI réussie')
}

const approvalItem = (review: MergeRequestReview): LightItem | null => {
  const item = (state: LightState, label: string): LightItem => ({ key: LightKey.Approval, state, label })
  if (review === MergeRequestReview.Approved) {
    return item(LightState.Ok, 'Approuvée')
  }
  if (review === MergeRequestReview.ChangesRequested) {
    return item(LightState.Ko, 'Changements demandés')
  }
  return review === MergeRequestReview.ReviewRequired ? item(LightState.Wait, 'Approbation attendue') : null
}

const stepsItem = (steps: TaskStep[]): LightItem[] => {
  if (steps.length === 0) {
    return []
  }
  const done = steps.filter((step) => step.done).length
  return [{ key: LightKey.Steps, state: done === steps.length ? LightState.Ok : LightState.Wait, label: `Étapes ${done}/${steps.length}` }]
}

const discussionsItem = (discussions: ForgeDiscussion[] | undefined): LightItem[] => {
  const open = (discussions ?? []).filter((discussion) => !discussion.resolved).length
  return open > 0 ? [{ key: LightKey.Discussions, state: LightState.Wait, label: plural(open, 'discussion ouverte', 'discussions ouvertes') }] : []
}

export const greenLightItems = (
  review: ReviewStatus | null,
  mergeRequest: MergeRequest | undefined,
  checks: ForgeChecks | null,
  steps: TaskStep[] = [],
  discussions?: ForgeDiscussion[],
): LightItem[] => {
  if (mergeRequest?.state === MergeRequestState.Merged) {
    return [{ key: LightKey.MergeRequest, state: LightState.Ok, label: `${mergeRequest.reference} fusionnée` }]
  }
  const items = [...stepsItem(steps), reviewItem(review)]
  if (!mergeRequest || mergeRequest.state !== MergeRequestState.Open) {
    return [...items, { key: LightKey.MergeRequest, state: LightState.Wait, label: 'Pas encore de MR' }]
  }
  const approval = approvalItem(mergeRequest.review)
  return [
    ...items,
    { key: LightKey.MergeRequest, state: mergeRequest.draft ? LightState.Wait : LightState.Ok, label: mergeRequest.draft ? `${mergeRequest.reference} en brouillon` : mergeRequest.reference },
    ciItem(checks),
    ...(approval ? [approval] : []),
    ...discussionsItem(discussions),
  ]
}

const FORGE_GATED = new Set([LightKey.Ci, LightKey.Approval])

export const autoMergeBlocker = (items: LightItem[]): LightItem | null =>
  items.find((item) => !FORGE_GATED.has(item.key) && item.state !== LightState.Ok) ?? null

export const greenLightSummary = (items: LightItem[]): { state: LightState; text: string } => {
  const blocking = items.find((item) => item.state === LightState.Ko) ?? items.find((item) => item.state === LightState.Wait)
  if (!blocking) {
    return { state: LightState.Ok, text: items[0]?.key === LightKey.MergeRequest ? 'Fusionnée : la tâche peut être nettoyée' : 'Prête à fusionner' }
  }
  const label = blocking.label
  const acronym = label.length > 1 && label[1] !== label[1].toLowerCase()
  return { state: blocking.state, text: `Pas encore : ${acronym ? label : label.charAt(0).toLowerCase() + label.slice(1)}` }
}
