import { AchievementStatus, countByStatus, TIERS } from '../achievements/achievementFilters'
import type { Achievement } from '../bridge/achievementMessages'
import type { CosmeticTier } from '../companions/cosmetics/cosmeticCatalog'
import { FILTER_CHIP, TIER_DOT, TIER_PLURAL_LABELS } from './achievementStyles'

interface AchievementFiltersProps {
  achievements: Achievement[]
  status: AchievementStatus
  tier: CosmeticTier | null
  onStatusChange: (status: AchievementStatus) => void
  onTierChange: (tier: CosmeticTier | null) => void
}

const STATUS_LABELS: Record<AchievementStatus, string> = {
  [AchievementStatus.All]: 'Tous',
  [AchievementStatus.InProgress]: 'En cours',
  [AchievementStatus.Unlocked]: 'Débloqués',
}

const STATUSES = Object.values(AchievementStatus)

export function AchievementFilters({ achievements, status, tier, onStatusChange, onTierChange }: AchievementFiltersProps) {
  return (
    <div className="flex flex-wrap items-center gap-1.5">
      <div role="group" aria-label="Filtrer par état" className="flex items-center gap-1.5">
        {STATUSES.map((candidate) => {
          const handleSelect = () => onStatusChange(candidate)
          return (
            <button key={candidate} type="button" aria-pressed={status === candidate} className={FILTER_CHIP} onClick={handleSelect}>
              {STATUS_LABELS[candidate]}
              <span className="text-tily-muted tabular-nums">{countByStatus(achievements, candidate)}</span>
            </button>
          )
        })}
      </div>
      <span className="mx-1.5 h-4 w-px bg-tily-line" aria-hidden="true" />
      <div role="group" aria-label="Filtrer par rareté" className="flex items-center gap-1.5">
        {TIERS.map((candidate) => {
          const selected = tier === candidate
          const handleToggle = () => onTierChange(selected ? null : candidate)
          return (
            <button key={candidate} type="button" aria-pressed={selected} className={FILTER_CHIP} onClick={handleToggle}>
              <span className={`size-[7px] rounded-full ${TIER_DOT[candidate]}`} />
              {TIER_PLURAL_LABELS[candidate]}
            </button>
          )
        })}
      </div>
    </div>
  )
}
