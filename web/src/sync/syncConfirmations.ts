export enum SyncConfirmationKind {
  RemoveDevice = 'removeDevice',
  Reset = 'reset',
  Disconnect = 'disconnect',
  Restore = 'restore',
  RenewRecoveryKey = 'renewRecoveryKey',
}

export interface SyncConfirmation {
  kind: SyncConfirmationKind
  id?: string
  name?: string
}

export interface SyncDisconnectOptions {
  erase: boolean
  removeThisPc: boolean
}

export interface SyncConfirmationText {
  title: string
  message: string
  confirmLabel: string
}

export const SYNC_ERASE_OPTION = 'Effacer aussi les données du Drive'
export const SYNC_ERASE_HINT = 'La synchronisation s’arrête aussi sur vos autres PC, et l’accès de Tily à votre compte Google est révoqué.'
export const SYNC_REMOVE_THIS_PC_OPTION = 'Retirer ce PC de la synchronisation'
export const SYNC_REMOVE_THIS_PC_HINT = 'Vos autres PC continuent de se synchroniser sans lui.'

export const NO_DISCONNECT_OPTIONS: SyncDisconnectOptions = { erase: false, removeThisPc: false }

export const syncConfirmationText = ({ kind, name }: SyncConfirmation): SyncConfirmationText => {
  switch (kind) {
    case SyncConfirmationKind.RemoveDevice:
      return {
        title: `Retirer « ${name ?? 'ce PC'} » de la synchronisation ?`,
        message: 'Ce PC ne pourra plus lire ni envoyer votre configuration. Une nouvelle clé de chiffrement est créée, une nouvelle clé de secours vous est affichée une seule fois et la phrase secrète devra être redéfinie.',
        confirmLabel: 'Retirer',
      }
    case SyncConfirmationKind.Reset:
      return {
        title: 'Repartir de zéro ?',
        message: 'Toutes les données de synchronisation sont effacées du Drive, puis ce PC devient le premier PC synchronisé. Vos autres PC devront être appairés à nouveau.',
        confirmLabel: 'Repartir de zéro',
      }
    case SyncConfirmationKind.Disconnect:
      return {
        title: 'Se déconnecter de Google ?',
        message: 'La connexion de ce PC à Google est oubliée. Votre configuration locale ne change pas.',
        confirmLabel: 'Se déconnecter',
      }
    case SyncConfirmationKind.Restore:
      return {
        title: 'Restaurer cette configuration ?',
        message: 'La configuration actuelle est d’abord sauvegardée, puis les réglages et la session de cette sauvegarde la remplacent.',
        confirmLabel: 'Restaurer',
      }
    case SyncConfirmationKind.RenewRecoveryKey:
      return {
        title: 'Renouveler la clé de secours ?',
        message: 'Une nouvelle clé de secours vous est affichée une seule fois ; l’ancienne ne permettra plus de rejoindre la synchronisation.',
        confirmLabel: 'Renouveler',
      }
  }
}
