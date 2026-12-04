import { ReviewCommentStatus, ReviewScope, type ReviewMergeRequest, type ReviewSummary } from '../bridge/reviewMessages'
import { openMergeRequest } from '../forge/mergeRequestActions'
import { useReviewStore } from '../store/reviewStore'
import { askClaudeReviewer } from '../review/reviewerActions'
import { closeReview, requestReview, testMergeRequestInWorktree } from '../review/reviewActions'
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

const handleAskReviewer = () => void askClaudeReviewer()

function ScopeButton({ scope, label, tip, active }: { scope: ReviewScope; label: string; tip: string; active: boolean }) {
  const handleClick = () => requestReview(scope)
  return (
    <button type="button" aria-pressed={active} data-tip={tip} className={`rounded px-[8px] py-[2px] text-[12px] ${active ? 'bg-tily-green-soft text-tily-green-deep' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`} onClick={handleClick}>
      {label}
    </button>
  )
}

function MergeRequestTitle({ mergeRequest }: { mergeRequest: ReviewMergeRequest }) {
  const handleOpen = () => openMergeRequest(mergeRequest.url, false)
  return (
    <span className="flex min-w-0 items-baseline gap-[6px] text-[12px] text-tily-ink-soft" data-review-merge-request={mergeRequest.reference}>
      <button type="button" className="shrink-0 cursor-pointer font-semibold text-tily-ink hover:underline" data-tip="Ouvrir dans le navigateur" onClick={handleOpen}>
        {mergeRequest.reference}
      </button>
      <span className="min-w-0 truncate text-tily-ink">{mergeRequest.title}</span>
      <span className="shrink-0">· {mergeRequest.author} ·</span>
      <span className="min-w-0 truncate font-mono text-[11px]">
        {mergeRequest.source} → {mergeRequest.target}
      </span>
    </span>
  )
}

export function ReviewHeader({ summary, scope, loading }: ReviewHeaderProps) {
  const branch = summary ? (summary.branch ?? 'HEAD détachée') : '…'
  const turn = useReviewStore((state) => state.turn)
  const mergeRequest = useReviewStore((state) => state.mergeRequest)
  const suggestions = summary?.comments.filter((comment) => comment.status === ReviewCommentStatus.Suggested).length ?? 0
  return (
    <header className="flex h-[40px] shrink-0 items-center gap-[10px] border-b border-tily-line pr-[6px] pl-[12px]">
      <span className="text-[13px] font-semibold text-tily-ink">Revue</span>
      {mergeRequest ? (
        <MergeRequestTitle mergeRequest={mergeRequest} />
      ) : (
        <>
          <span className="min-w-0 truncate text-[12px] text-tily-ink-soft" data-tip={summary?.root}>
            {branch} {scope === ReviewScope.Turn ? '·' : '→'} {summary?.baseLabel ?? '…'}
          </span>
          <span role="group" aria-label="Portée de la revue" className="flex shrink-0 items-center gap-[2px] rounded-md border border-tily-line p-[2px]">
            {SCOPES.map((entry) => (
              <ScopeButton key={entry.scope} {...entry} active={entry.scope === scope} />
            ))}
            {turn && <ScopeButton scope={ReviewScope.Turn} label={turn.label.charAt(0).toUpperCase() + turn.label.slice(1)} tip="Seulement ce que Claude a changé pendant ce tour" active={scope === ReviewScope.Turn} />}
          </span>
        </>
      )}
      {suggestions > 0 && (
        <span className="shrink-0 rounded-full bg-tily-green-soft px-[8px] py-[1px] text-[11px] text-tily-green-deep" data-tip="À garder ou écarter dans les remarques">
          Relecteur : {suggestions > 1 ? `${suggestions} suggestions` : '1 suggestion'}
        </span>
      )}
      <span className="min-w-0 flex-1 truncate text-[12px] text-tily-muted">{loading ? 'Lecture…' : summary ? progressLabel(summary) : ''}</span>
      {mergeRequest && (
        <button type="button" className="shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover" data-tip="Un worktree sur la version relue de la MR, pour lancer l’application, avec Claude si besoin ; vos remarques restent en brouillon" onClick={testMergeRequestInWorktree}>
          Tester dans un worktree
        </button>
      )}
      <button type="button" className="shrink-0 cursor-pointer rounded border border-tily-line px-[8px] py-[2px] text-[12px] text-tily-ink hover:bg-tily-green-hover" data-tip="Un second Claude relit la même portée dans un onglet de ce workspace, sans prendre le focus, et propose ses remarques" onClick={handleAskReviewer}>
        Faire relire par Claude
      </button>
      <GitToolButton icon={IconName.Refresh} tip={mergeRequest ? 'Récupérer la dernière version de la MR' : 'Relire la copie de travail'} onClick={handleRefresh(scope)} />
      <button type="button" className={PANEL_HEADER_BUTTON} aria-label="Fermer la revue" data-tip="Fermer (Échap)" onClick={closeReview}>
        <Icon name={IconName.Close} />
      </button>
    </header>
  )
}
