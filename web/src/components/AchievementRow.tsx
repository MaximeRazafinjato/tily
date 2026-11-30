import { cosmeticNameOf } from '../achievements/achievementActions'
import type { Achievement } from '../bridge/achievementMessages'
import { Icon } from './Icon'
import { IconName } from './iconName'

interface AchievementRowProps {
  achievement: Achievement
}

const DATE_FORMAT = new Intl.DateTimeFormat('fr-FR', { day: 'numeric', month: 'long', year: 'numeric' })

const formatNumber = (value: number): string => value.toLocaleString('fr-FR')

export function AchievementRow({ achievement }: AchievementRowProps) {
  const { name, description, progress, goal, reward, unlockedAt } = achievement
  const done = unlockedAt !== undefined
  const percent = Math.round((progress / goal) * 100)
  const status = unlockedAt ? `Débloqué le ${DATE_FORMAT.format(new Date(unlockedAt))}` : `${formatNumber(progress)} / ${formatNumber(goal)}`

  return (
    <li className={`flex items-center gap-3 rounded-md border px-3 py-2 ${done ? 'border-tily-green/40 bg-tily-green-soft/40' : 'border-tily-line bg-tily-paper'}`}>
      <span className={`grid size-7 shrink-0 place-items-center rounded-full ${done ? 'bg-tily-green-soft text-tily-green-deep' : 'bg-tily-panel text-tily-muted'}`}>
        <Icon name={done ? IconName.Star : IconName.Lock} size={13} />
      </span>
      <span className="min-w-0 flex-1">
        <span className="flex items-center gap-1.5">
          <span className="truncate text-[12px] font-semibold text-tily-ink">{name}</span>
          <span className="shrink-0 text-[11px] text-tily-muted">{`→ ${cosmeticNameOf(reward)}`}</span>
        </span>
        <span className="block truncate text-[11px] text-tily-muted">{description}</span>
        {!done && (
          <span className="mt-1 block h-[3px] overflow-hidden rounded-full bg-tily-line" role="progressbar" aria-valuemin={0} aria-valuemax={goal} aria-valuenow={progress} aria-label={`Progression de « ${name} »`}>
            <span className="block h-full rounded-full bg-tily-green" style={{ width: `${percent}%` }} />
          </span>
        )}
      </span>
      <span className="shrink-0 text-right text-[11px] text-tily-muted">{status}</span>
    </li>
  )
}
