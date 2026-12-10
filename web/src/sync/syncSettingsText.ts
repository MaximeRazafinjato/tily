import { SyncJoinMethod, SyncOperation, SyncPhase } from '../bridge/syncMessages'

const DATE_FORMAT = new Intl.DateTimeFormat('fr-FR', { dateStyle: 'medium', timeStyle: 'short' })
const SECONDS_PER_MINUTE = 60
const MILLISECONDS_PER_SECOND = 1000

export const SYNC_REVOKED_MESSAGE = 'L’accès Google de ce PC a été révoqué : reconnectez-le.'

export const SYNC_PHASE_MESSAGES: Partial<Record<SyncPhase, string>> = {
  [SyncPhase.Unavailable]: 'La synchronisation n’est pas disponible dans cette version de Tily (identifiant Google absent).',
  [SyncPhase.NeedsPairing]: 'Ce compte Google est déjà synchronisé avec un autre PC. Pour y ajouter ce PC, saisissez le code affiché par un PC appairé, la phrase secrète ou la clé de secours.',
  [SyncPhase.KeysLost]: 'Les clés de ce PC sont illisibles : appairez-le à nouveau.',
  [SyncPhase.Removed]: 'Ce PC a été retiré de la synchronisation. Rejoignez-la à nouveau ou déconnectez-vous.',
  [SyncPhase.Diverged]: 'Registre des PC divergent : un PC retiré tente peut-être de se maintenir. Rejoignez la synchronisation à nouveau, ou repartez de zéro.',
  [SyncPhase.RemoteMissing]: 'Les données de synchronisation ont disparu du Drive.',
}

export const SYNC_METHOD_LABELS: Record<SyncJoinMethod, string> = {
  [SyncJoinMethod.Code]: 'code d’appairage',
  [SyncJoinMethod.Passphrase]: 'phrase secrète',
  [SyncJoinMethod.Recovery]: 'clé de secours',
}

export const SYNC_OPERATION_LABELS: Record<SyncOperation, string> = {
  [SyncOperation.Sending]: 'Envoi en cours…',
  [SyncOperation.Receiving]: 'Récupération en cours…',
  [SyncOperation.Applying]: 'Application en cours…',
  [SyncOperation.Pairing]: 'Appairage en cours…',
  [SyncOperation.Rotating]: 'Changement de clé en cours…',
  [SyncOperation.Disconnecting]: 'Déconnexion en cours…',
  [SyncOperation.Republishing]: 'Republication en cours…',
}

export const formatSyncDate = (iso: string | undefined): string => {
  if (!iso) {
    return ''
  }
  const date = new Date(iso)
  return Number.isNaN(date.getTime()) ? '' : DATE_FORMAT.format(date)
}

export const syncSecondsLeft = (expiresAt: string | undefined, now: number): number => {
  const end = expiresAt ? new Date(expiresAt).getTime() : Number.NaN
  return Number.isNaN(end) ? 0 : Math.max(0, Math.ceil((end - now) / MILLISECONDS_PER_SECOND))
}

export const formatSyncCountdown = (seconds: number): string => `${Math.floor(seconds / SECONDS_PER_MINUTE)}:${String(seconds % SECONDS_PER_MINUTE).padStart(2, '0')}`
