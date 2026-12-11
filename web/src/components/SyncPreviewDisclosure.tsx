import type { ReactNode } from 'react'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { SYNC_DISCLOSURE, SYNC_DISCLOSURE_SUMMARY, SYNC_RECEIVED_TEXT } from './syncDialogStyles'

interface SyncPreviewDisclosureProps {
  label: string
  children: ReactNode
}

export function SyncPreviewDisclosure({ label, children }: SyncPreviewDisclosureProps) {
  return (
    <details className={SYNC_DISCLOSURE}>
      <summary className={SYNC_DISCLOSURE_SUMMARY}>
        <Icon name={IconName.Chevron} size={10} className="shrink-0 transition-transform duration-[120ms] ease-out group-open:rotate-90" />
        <span className="min-w-0 break-all">{label}</span>
      </summary>
      <pre className={SYNC_RECEIVED_TEXT}>{children}</pre>
    </details>
  )
}
