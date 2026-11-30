import { eventNameOf } from '../achievements/achievementActions'
import type { EventAchievement } from '../bridge/achievementMessages'
import { useSeasonStore } from '../store/seasonStore'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { SettingsGroupTitle } from './SettingsGroupTitle'

interface EventAchievementsGroupProps {
  achievements: EventAchievement[]
}

const DATE_FORMAT = new Intl.DateTimeFormat('fr-FR', { day: 'numeric', month: 'long', year: 'numeric' })

const formatNumber = (value: number): string => value.toLocaleString('fr-FR')

export function EventAchievementsGroup({ achievements }: EventAchievementsGroupProps) {
  const currentYear = useSeasonStore((store) => store.season?.event.year)
  if (achievements.length === 0) {
    return null
  }
  const keyOf = (achievement: EventAchievement) => `${achievement.event}:${achievement.eventYear ?? currentYear ?? ''}`
  const groups = [...new Set(achievements.map(keyOf))].sort().reverse()
  return (
    <>
      {groups.map((group) => {
        const inGroup = achievements.filter((achievement) => keyOf(achievement) === group)
        const [event, year] = group.split(':')
        const unlocked = inGroup.filter((achievement) => achievement.unlockedAt).length
        return (
          <section key={group} className="flex flex-col gap-1.5">
            <SettingsGroupTitle title={`${eventNameOf(event, Number(year) || undefined)} · ${unlocked} / ${inGroup.length}`} />
            <ul className="flex flex-col gap-1.5">
              {inGroup.map((achievement) => {
                const done = achievement.unlockedAt !== undefined
                const hidden = achievement.secret && !done
                const percent = Math.round((achievement.progress / achievement.goal) * 100)
                return (
                  <li key={achievement.id} className={`flex items-center gap-3 rounded-md border px-3 py-2 ${done ? 'border-tily-green/40 bg-tily-green-soft/40' : 'border-tily-line bg-tily-paper'}`}>
                    <span className={`grid size-7 shrink-0 place-items-center rounded-full ${done ? 'bg-tily-green-soft text-tily-green-deep' : 'bg-tily-panel text-tily-muted'}`}>
                      <Icon name={done ? IconName.Star : IconName.Lock} size={13} />
                    </span>
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-[12px] font-semibold text-tily-ink">{hidden ? 'Succès secret' : achievement.name}</span>
                      <span className="block truncate text-[11px] text-tily-muted">{hidden ? '???' : achievement.description}</span>
                      {!done && !hidden && (
                        <span className="mt-1 block h-[3px] overflow-hidden rounded-full bg-tily-line" role="progressbar" aria-valuemin={0} aria-valuemax={achievement.goal} aria-valuenow={achievement.progress} aria-label={`Progression de « ${achievement.name} »`}>
                          <span className="block h-full rounded-full bg-tily-green" style={{ width: `${percent}%` }} />
                        </span>
                      )}
                    </span>
                    <span className="shrink-0 text-right text-[11px] text-tily-muted">{done && achievement.unlockedAt ? `Débloqué le ${DATE_FORMAT.format(new Date(achievement.unlockedAt))}` : hidden ? '' : `${formatNumber(achievement.progress)} / ${formatNumber(achievement.goal)}`}</span>
                  </li>
                )
              })}
            </ul>
          </section>
        )
      })}
    </>
  )
}
