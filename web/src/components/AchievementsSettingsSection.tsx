import { useState } from 'react'
import { AchievementStatus, tierGroupsOf } from '../achievements/achievementFilters'
import type { CosmeticTier } from '../companions/cosmetics/cosmeticCatalog'
import { useAchievementStore } from '../store/achievementStore'
import { AchievementFilters } from './AchievementFilters'
import { AchievementRow } from './AchievementRow'
import { AchievementStats } from './AchievementStats'
import { EventAchievementsGroup } from './EventAchievementsGroup'
import { AchievementSummary } from './AchievementSummary'
import { TIER_DOT, TIER_PLURAL_LABELS } from './achievementStyles'
import { SettingsGroupTitle } from './SettingsGroupTitle'
import { SettingsPanel } from './SettingsPanel'
import { SETTINGS_HINT } from './settingsStyles'

interface AchievementsSettingsSectionProps {
  title: string
}

const SECTION_TIP = 'Tily compte votre activité et débloque à chaque succès un cosmétique de la garde-robe des compagnons. Les statistiques restent sur ce poste, hors des préférences exportées.'

export function AchievementsSettingsSection({ title }: AchievementsSettingsSectionProps) {
  const snapshot = useAchievementStore((state) => state.snapshot)
  const [status, setStatus] = useState(AchievementStatus.All)
  const [tier, setTier] = useState<CosmeticTier | null>(null)
  const [statsOpen, setStatsOpen] = useState(true)
  if (!snapshot) {
    return null
  }
  const { stats, achievements } = snapshot
  const groups = tierGroupsOf(achievements, status, tier)
  const handleStatsToggle = () => setStatsOpen((open) => !open)

  return (
    <SettingsPanel title={title} tip={SECTION_TIP} grid={false}>
      <SettingsGroupTitle title="Statistiques" expanded={statsOpen} onToggle={handleStatsToggle} />
      {statsOpen && <AchievementStats stats={stats} />}
      <SettingsGroupTitle title="Succès" />
      <AchievementSummary achievements={achievements} />
      <AchievementFilters achievements={achievements} status={status} tier={tier} onStatusChange={setStatus} onTierChange={setTier} />
      {groups.length === 0 && <p className={`${SETTINGS_HINT} py-3`}>Aucun succès ne correspond à ces filtres.</p>}
      {groups.map((group) => (
        <section key={group.tier} className="flex flex-col gap-1.5">
          <h4 className="mt-1 flex items-center gap-1.5 text-[12px] font-semibold text-tily-ink">
            <span className={`size-[7px] rounded-full ${TIER_DOT[group.tier]}`} />
            {TIER_PLURAL_LABELS[group.tier]}
            <span className="font-normal text-tily-muted tabular-nums">{`${group.unlocked} / ${group.total}`}</span>
          </h4>
          <ul className="flex flex-col gap-1.5">
            {group.achievements.map((achievement) => (
              <AchievementRow key={achievement.id} achievement={achievement} />
            ))}
          </ul>
        </section>
      ))}
      <EventAchievementsGroup achievements={snapshot.eventAchievements} />
    </SettingsPanel>
  )
}
