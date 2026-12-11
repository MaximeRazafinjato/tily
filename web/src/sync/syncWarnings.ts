import { SyncCategory } from '../bridge/syncMessages'

export enum SyncWarningKind {
  Activation = 'activation',
  Categories = 'categories',
}

export interface SyncWarningRequest {
  kind: SyncWarningKind
  categories: Record<SyncCategory, boolean>
  name?: string
}

export const SYNC_CATEGORIES: SyncCategory[] = [SyncCategory.Preferences, SyncCategory.Shortcuts, SyncCategory.Session, SyncCategory.Addresses, SyncCategory.Notes, SyncCategory.Text]

export const SYNC_SESSION_DEPENDENTS: SyncCategory[] = [SyncCategory.Addresses, SyncCategory.Notes, SyncCategory.Text]

export const SYNC_CATEGORY_LABELS: Record<SyncCategory, string> = {
  [SyncCategory.Preferences]: 'Préférences et apparence',
  [SyncCategory.Shortcuts]: 'Raccourcis',
  [SyncCategory.Session]: 'Session',
  [SyncCategory.Addresses]: 'Adresses des panes navigateur',
  [SyncCategory.Notes]: 'Notes',
  [SyncCategory.Text]: 'Texte des panes',
}

export const SYNC_CATEGORY_CONTENTS: Record<SyncCategory, string> = {
  [SyncCategory.Preferences]: 'taille de police, accent, ambiance (sans les médias ni les couleurs et tenues par projet), notifications (sons Windows nommés), Git (fetch automatique)',
  [SyncCategory.Shortcuts]: 'touche Leader, délai et raccourcis personnalisés',
  [SyncCategory.Session]: 'noms des workspaces, des groupes et des onglets, disposition des panes et leurs dossiers situés sous vos racines de projets. Ces noms ne sont visibles par Claude Code qu’après leur validation.',
  [SyncCategory.Addresses]: 'adresses des panes navigateur réduites à l’hôte et au chemin',
  [SyncCategory.Notes]: 'notes des workspaces et des groupes',
  [SyncCategory.Text]: 'texte affiché dans les terminaux',
}

export const SYNC_ACTIVATION_WARNING =
  'Tily va créer, dans votre Google Drive personnel, un dossier caché contenant votre configuration chiffrée et signée. Ce dossier n’apparaît pas dans « Mon Drive » mais dans Drive > Paramètres > Gérer les applications, d’où vous pouvez le supprimer. Google peut voir le nombre de fichiers, leurs tailles arrondies, les dates d’envoi, le nombre de PC appairés et les dates des changements du registre des PC, jamais leur contenu ni leurs noms.'

export const SYNC_CONFIDENTIAL_WARNING =
  'Ces données peuvent être confidentielles. Elles sont chiffrées sur le Drive, et lisibles par Claude Code une fois validées. Une note peut aussi servir à lancer des commandes dans un terminal.'

export const SYNC_SESSION_WARNING = 'Une fois validés, les noms reçus sont lus par Claude Code via tily_layout.'

const CONFIDENTIAL_CATEGORIES: SyncCategory[] = [SyncCategory.Notes, SyncCategory.Text]

export const syncCategoryDisabled = (category: SyncCategory, categories: Record<SyncCategory, boolean>): boolean =>
  SYNC_SESSION_DEPENDENTS.includes(category) && !categories[SyncCategory.Session]

export const effectiveSyncCategories = (categories: Record<SyncCategory, boolean>): Record<SyncCategory, boolean> =>
  Object.fromEntries(SYNC_CATEGORIES.map((category) => [category, categories[category] && !syncCategoryDisabled(category, categories)])) as Record<SyncCategory, boolean>

export const checkedSyncCategories = (categories: Record<SyncCategory, boolean>): SyncCategory[] => {
  const effective = effectiveSyncCategories(categories)
  return SYNC_CATEGORIES.filter((category) => effective[category])
}

const newlyChecked = (previous: Record<SyncCategory, boolean>, next: Record<SyncCategory, boolean>): SyncCategory[] => {
  const before = checkedSyncCategories(previous)
  return checkedSyncCategories(next).filter((category) => !before.includes(category))
}

export const syncCategoryWarnings = (previous: Record<SyncCategory, boolean>, next: Record<SyncCategory, boolean>): string[] => {
  const added = newlyChecked(previous, next)
  return [
    ...(added.includes(SyncCategory.Session) ? [SYNC_SESSION_WARNING] : []),
    ...(added.some((category) => CONFIDENTIAL_CATEGORIES.includes(category)) ? [SYNC_CONFIDENTIAL_WARNING] : []),
  ]
}

export const syncActivationContents = (categories: Record<SyncCategory, boolean>): string[] =>
  checkedSyncCategories(categories).map((category) => `${SYNC_CATEGORY_LABELS[category]} : ${SYNC_CATEGORY_CONTENTS[category]}`)

export const syncWarningParagraphs = (request: SyncWarningRequest, previous: Record<SyncCategory, boolean>): string[] => {
  if (request.kind === SyncWarningKind.Categories) {
    return syncCategoryWarnings(previous, request.categories)
  }
  const checked = checkedSyncCategories(request.categories)
  return [
    SYNC_ACTIVATION_WARNING,
    ...syncActivationContents(request.categories),
    ...(checked.includes(SyncCategory.Session) ? [SYNC_SESSION_WARNING] : []),
    ...(checked.some((category) => CONFIDENTIAL_CATEGORIES.includes(category)) ? [SYNC_CONFIDENTIAL_WARNING] : []),
  ]
}
