import { ReviewScope, type ReviewSummary } from '../bridge/reviewMessages'
import { useReviewStore } from '../store/reviewStore'
import { closeReview, requestReview } from '../review/reviewActions'
import { GitToolButton } from './GitToolButton'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { PANEL_HEADER_BUTTON } from './rightPanelStyles'

interface ReviewHeaderProps {
  summary: ReviewSummary | null
  scope: ReviewScope
  loading: boolean
}

const SCOPES: { scope: ReviewScope; label: string; tip: string }[] = [
  { scope: ReviewScope.Branch, label: 'Toute la branche', tip: 'Tout ce que la branche change contre sa base, non commité compris' },
  { scope: ReviewScope.SinceReview, label: 'Depuis ma revue', tip: 'Seulement ce qui a changé depuis le dernier envoi de remarques' },
  { scope: ReviewScope.Uncommitted, label: 'Non commité', tip: 'Ce qui n’est pas encore commité' },
]

const plural = (count: number, one: string, several: string): string => `${count} ${count === 1 ? one : several}`

const progressLabel = (summary: ReviewSummary): string =>
  summary.files.length === 0
    ? 'Rien à relire'
    : `${summary.seenCount}/${plural(summary.files.length, 'fichier vu', 'fichiers vus')} · ${plural(summary.remainingLines, 'ligne restante', 'lignes restantes')}`

const handleRefresh = (scope: ReviewScope) => () => requestReview(scope)

function ScopeButton({ scope, label, tip, active }: { scope: ReviewScope; label: string; tip: string; active: boolean }) {
  const handleClick = () => requestReview(scope)
  return (
    <button type="button" aria-pressed={active} data-tip={tip} className={`rounded px-[8px] py-[2px] text-[12px] ${active ? 'bg-tily-green-soft text-tily-green-deep' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`} onClick={handleClick}>
      {label}
    </button>
  )
}

export function ReviewHeader({ summary, scope, loading }: ReviewHeaderProps) {
  const branch = summary ? (summary.branch ?? 'HEAD détachée') : '…'
  const turn = useReviewStore((state) => state.turn)
  return (
    <header className="flex h-[40px] shrink-0 items-center gap-[10px] border-b border-tily-line pr-[6px] pl-[12px]">
      <span className="text-[13px] font-semibold text-tily-ink">Revue</span>
      <span className="min-w-0 truncate text-[12px] text-tily-ink-soft" data-tip={summary?.root}>
        {branch} {scope === ReviewScope.Turn ? '·' : '→'} {summary?.baseLabel ?? '…'}
      </span>
      <span role="group" aria-label="Portée de la revue" className="flex shrink-0 items-center gap-[2px] rounded-md border border-tily-line p-[2px]">
        {SCOPES.map((entry) => (
          <ScopeButton key={entry.scope} {...entry} active={entry.scope === scope} />
        ))}
        {turn && <ScopeButton scope={ReviewScope.Turn} label={turn.label.charAt(0).toUpperCase() + turn.label.slice(1)} tip="Seulement ce que Claude a changé pendant ce tour" active={scope === ReviewScope.Turn} />}
      </span>
      <span className="min-w-0 flex-1 truncate text-[12px] text-tily-muted">{loading ? 'Lecture…' : summary ? progressLabel(summary) : ''}</span>
      <GitToolButton icon={IconName.Refresh} tip="Relire la copie de travail" onClick={handleRefresh(scope)} />
      <button type="button" className={PANEL_HEADER_BUTTON} aria-label="Fermer la revue" data-tip="Fermer (Échap)" onClick={closeReview}>
        <Icon name={IconName.Close} />
      </button>
    </header>
  )
}
