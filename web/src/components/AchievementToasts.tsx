import { cosmeticNameOf, openAchievements } from '../achievements/achievementActions'
import { TIER_LABELS } from '../companions/cosmetics/cosmeticCatalog'
import { useAchievementStore } from '../store/achievementStore'
import { Icon } from './Icon'
import { IconName } from './iconName'

const TIER_BORDER: Record<string, string> = {
  common: 'border-tily-tier-common/70',
  rare: 'border-tily-tier-rare/70',
  legendary: 'border-tily-tier-legendary shadow-[0_0_18px_var(--color-tily-tier-legendary)]',
}

export function AchievementToasts() {
  const toasts = useAchievementStore((state) => state.toasts)
  if (toasts.length === 0) {
    return null
  }

  return (
    <div role="region" aria-live="polite" aria-label="Succès débloqués" className="pointer-events-none absolute top-11 right-3 z-20 flex w-[340px] max-w-[calc(100vw-24px)] flex-col gap-2">
      {toasts.map(({ key, achievement }) => {
        const handleOpen = () => openAchievements(key)
        const handleDismiss = () => useAchievementStore.getState().dismissToast(key)
        return (
          <div key={key} role="status" className={`pointer-events-auto flex items-start gap-1 rounded-lg border bg-tily-panel py-1 pr-1.5 pl-1 text-[12px] shadow-xl ${TIER_BORDER[achievement.tier]}`}>
            <button type="button" className="flex min-w-0 flex-1 cursor-pointer items-center gap-2.5 rounded px-2 py-1.5 text-left hover:bg-tily-green-hover" data-tip="Voir les succès" onClick={handleOpen}>
              <span className="grid size-8 shrink-0 place-items-center rounded-full bg-tily-green-soft text-tily-green-deep">
                <Icon name={IconName.Star} size={15} />
              </span>
              <span className="min-w-0 flex-1">
                <span className="block text-[11px] text-tily-muted">{`Succès débloqué · ${TIER_LABELS[achievement.tier]}`}</span>
                <span className="block truncate font-semibold text-tily-ink">{achievement.name}</span>
                <span className="block truncate text-tily-ink-soft">{`${cosmeticNameOf(achievement.reward)} rejoint la garde-robe`}</span>
              </span>
            </button>
            <button type="button" className="mt-1.5 flex size-[18px] shrink-0 cursor-pointer items-center justify-center rounded text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink" aria-label="Fermer la notification" data-tip="Fermer" onClick={handleDismiss}>
              <Icon name={IconName.Close} size={10} />
            </button>
          </div>
        )
      })}
    </div>
  )
}
