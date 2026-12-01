import { StatGroup, type StatValue } from '../bridge/achievementMessages'

interface AchievementStatsProps {
  stats: StatValue[]
}

const GROUP_LABELS: Record<StatGroup, string> = {
  [StatGroup.Agents]: 'Agents',
  [StatGroup.Companions]: 'Compagnons',
  [StatGroup.Usage]: 'Utilisation',
  [StatGroup.Git]: 'Git',
  [StatGroup.Noel]: 'Noël',
}

const GROUPS = Object.values(StatGroup)

export function AchievementStats({ stats }: AchievementStatsProps) {
  return (
    <div className="grid grid-cols-2 gap-3">
      {GROUPS.map((group) => (
        <section key={group} className="rounded-md border border-tily-line bg-tily-paper px-3 py-2">
          <h5 className="mb-1 text-[12px] font-semibold text-tily-ink">{GROUP_LABELS[group]}</h5>
          <dl className="grid grid-cols-[minmax(0,1fr)_auto] gap-x-3 gap-y-0.5 text-[12px]">
            {stats
              .filter((stat) => stat.group === group)
              .map((stat) => (
                <div key={stat.stat} className="contents">
                  <dt className="truncate text-tily-muted">{stat.label}</dt>
                  <dd className={`text-right tabular-nums ${stat.value > 0 ? 'text-tily-ink' : 'text-tily-muted'}`}>{stat.value.toLocaleString('fr-FR')}</dd>
                </div>
              ))}
          </dl>
        </section>
      ))}
    </div>
  )
}
