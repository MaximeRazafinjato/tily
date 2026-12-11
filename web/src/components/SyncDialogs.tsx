import { useShallow } from 'zustand/react/shallow'
import { useSyncStore } from '../store/syncStore'
import { SyncAlertBanner } from './SyncAlertBanner'
import { SyncConfirmDialog } from './SyncConfirmDialog'
import { SyncDeviceToasts } from './SyncDeviceToasts'
import { SyncJoinReviewDialog } from './SyncJoinReviewDialog'
import { SyncPairingRequestDialog } from './SyncPairingRequestDialog'
import { SyncPreviewDialog } from './SyncPreviewDialog'
import { SyncRecoveryKeyDialog } from './SyncRecoveryKeyDialog'
import { SyncRescueDialog } from './SyncRescueDialog'
import { SyncWarningDialog } from './SyncWarningDialog'

function SyncModal() {
  const { rescue, recoveryKey, warning, confirmation, pairingRequest, joinReview, preview } = useSyncStore(
    useShallow((store) => ({
      rescue: store.rescue,
      recoveryKey: store.recoveryKey,
      warning: store.warning,
      confirmation: store.confirmation,
      pairingRequest: store.pairingRequest,
      joinReview: store.joinReview,
      preview: store.preview,
    })),
  )
  if (rescue) {
    return <SyncRescueDialog rescue={rescue} />
  }
  if (recoveryKey) {
    return <SyncRecoveryKeyDialog key={recoveryKey} recoveryKey={recoveryKey} />
  }
  if (confirmation) {
    return <SyncConfirmDialog key={`${confirmation.kind}-${confirmation.id ?? ''}`} confirmation={confirmation} />
  }
  if (warning) {
    return <SyncWarningDialog warning={warning} />
  }
  if (pairingRequest) {
    return <SyncPairingRequestDialog key={pairingRequest.id} request={pairingRequest} />
  }
  if (joinReview) {
    return <SyncJoinReviewDialog key={JSON.stringify(joinReview)} review={joinReview} />
  }
  return preview ? <SyncPreviewDialog key={preview.id} preview={preview} /> : null
}

export function SyncDialogs() {
  return (
    <>
      <SyncDeviceToasts />
      <SyncAlertBanner toast />
      <SyncModal />
    </>
  )
}
