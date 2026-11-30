import { isUnlocked, TIERS } from '../achievements/achievementFilters'
import type { Achievement } from '../bridge/achievementMessages'
import { WARDROBE_SIZE } from '../companions/cosmetics/cosmeticCatalog'
import { TIER_DOT, TIER_PLURAL_LABELS } from './achievementStyles'

interface AchievementSummaryProps {
  achievements: Achievement[]
}

export function AchievementSummary({ achievements }: AchievementSummaryProps) {
  const unlocked = achievements.filter(isUnlocked).length
  const cosmetics = WARDROBE_SIZE - achievements.filter((achievement) => achievement.locked).length
  const percent = Math.round((unlocked / achievements.length) * 100)

  return (
    <div className="flex items-center gap-5 rounded-lg border border-tily-line bg-tily-paper px-4 py-3">
      <div className="shrink-0">
        <div className="text-[22px] leading-none font-semibold text-tily-ink tabular-nums">
          {unlocked}
          <span className="text-[13px] font-normal text-tily-muted">{` / ${achievements.length}`}</span>
        </div>
        <div className="mt-1 text-[11px] text-tily-muted">succès débloqués</div>
      </div>
      <div className="min-w-0 flex-1">
        <div className="h-[6px] overflow-hidden rounded-full bg-tily-line" role="progressbar" aria-valuemin={0} aria-valuemax={achievements.length} aria-valuenow={unlocked} aria-label="Succès débloqués">
          <div className="h-full rounded-full bg-tily-green" style={{ width: `${percent}%` }} />
        </div>
        <div className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1 text-[11px] text-tily-muted">
          {TIERS.map((tier) => {
            const ofTier = achievements.filter((achievement) => achievement.tier === tier)
            return (
              <span key={tier} className="flex items-center gap-1.5">
                <span className={`size-[7px] rounded-full ${TIER_DOT[tier]}`} />
                {`${TIER_PLURAL_LABELS[tier]} ${ofTier.filter(isUnlocked).length} / ${ofTier.length}`}
              </span>
            )
          })}
          <span className="ml-auto text-tily-ink-soft">{`Garde-robe ${cosmetics} / ${WARDROBE_SIZE}`}</span>
        </div>
      </div>
    </div>
  )
}
