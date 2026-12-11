import type { ReactNode } from 'react'
import { SYNC_CARD, SYNC_CARD_TITLE, SYNC_HINT } from './syncDialogStyles'

interface SyncPreviewCardProps {
  title: string
  version?: number
  children: ReactNode
}

export function SyncPreviewCard({ title, version, children }: SyncPreviewCardProps) {
  return (
    <section className={SYNC_CARD}>
      <header className="flex items-baseline justify-between gap-3">
        <h3 className={SYNC_CARD_TITLE}>{title}</h3>
        {version !== undefined && <span className={SYNC_HINT}>{`version ${version}`}</span>}
      </header>
      {children}
    </section>
  )
}
