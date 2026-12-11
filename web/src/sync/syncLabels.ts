import { SyncAlertKind, SyncJoinMethod, SyncPreviewNameKind } from '../bridge/syncMessages'
import { SyncNoteKind } from './syncQuarantine'

const UNKNOWN_DATE = 'date inconnue'
const KIBIBYTE = 1024

const dateFormat = new Intl.DateTimeFormat('fr-FR', { dateStyle: 'long', timeStyle: 'short' })

export const SYNC_JOIN_METHOD_LABELS: Record<SyncJoinMethod, string> = {
  [SyncJoinMethod.Code]: 'code d’appairage',
  [SyncJoinMethod.Passphrase]: 'phrase secrète',
  [SyncJoinMethod.Recovery]: 'clé de secours',
}

export const SYNC_ALERT_TEXTS: Record<SyncAlertKind, string> = {
  [SyncAlertKind.Diverged]: 'Registre divergent : un PC retiré tente peut-être de se maintenir. Vérifiez la liste des PC.',
  [SyncAlertKind.StaleKey]: 'Un PC envoie avec une ancienne clé : un PC retiré tente peut-être de se maintenir.',
}

export const SYNC_NAME_KIND_LABELS: Record<SyncPreviewNameKind, string> = {
  [SyncPreviewNameKind.Workspace]: 'Workspace',
  [SyncPreviewNameKind.Group]: 'Groupe',
  [SyncPreviewNameKind.Tab]: 'Onglet',
}

export const SYNC_NOTE_KIND_LABELS: Record<SyncNoteKind, string> = {
  [SyncNoteKind.Workspace]: 'Note du workspace',
  [SyncNoteKind.Group]: 'Note du groupe',
}

export const formatSyncDate = (iso: string | undefined): string => {
  if (!iso) {
    return UNKNOWN_DATE
  }
  const date = new Date(iso)
  return Number.isNaN(date.getTime()) ? UNKNOWN_DATE : dateFormat.format(date)
}

export const formatSyncBytes = (bytes: number): string => (bytes < KIBIBYTE ? `${bytes} o` : `${Math.ceil(bytes / KIBIBYTE)} Kio`)
