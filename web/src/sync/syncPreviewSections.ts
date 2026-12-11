import { SyncCategory, type SyncPreview, type SyncPreviewChange, type SyncPreviewSession } from '../bridge/syncMessages'

export interface SyncPreviewSectionModel {
  category: SyncCategory
  version?: number
  changes: SyncPreviewChange[]
  omitted?: number
}

const DISPLAY_ORDER: SyncCategory[] = [SyncCategory.Session, SyncCategory.Preferences, SyncCategory.Shortcuts, SyncCategory.Notes, SyncCategory.Addresses, SyncCategory.Text]

const receivedCategories = ({ notes, text, addresses }: SyncPreview, session: SyncPreviewSession | undefined): SyncCategory[] => [
  ...(session ? [SyncCategory.Session] : []),
  ...(notes.length > 0 ? [SyncCategory.Notes] : []),
  ...((addresses?.panes ?? 0) > 0 ? [SyncCategory.Addresses] : []),
  ...(text.length > 0 ? [SyncCategory.Text] : []),
]

export const syncPreviewSections = (preview: SyncPreview, session: SyncPreviewSession | undefined): SyncPreviewSectionModel[] => {
  const listed = new Map(preview.categories.map((category) => [category.category, category]))
  const missing = receivedCategories(preview, session).filter((category) => !listed.has(category))
  const sections: SyncPreviewSectionModel[] = [...preview.categories, ...missing.map((category) => ({ category, changes: [] }))]
  return sections.sort((left, right) => DISPLAY_ORDER.indexOf(left.category) - DISPLAY_ORDER.indexOf(right.category))
}
