import type { ChangeEvent } from 'react'
import { dayNames, ONCE, type RecurrenceDraft } from '../model/missions'
import { RecurrenceEvery } from '../model/session'

interface MissionRecurrenceFieldsProps {
  value: RecurrenceDraft
  onChange: (patch: Partial<RecurrenceDraft>) => void
}

const CHOICE = 'cursor-pointer rounded border px-[10px] py-[4px] text-[12px]'
const INPUT = 'rounded border border-tily-line bg-tily-paper px-2 py-[3px] text-[12px] text-tily-ink outline-none focus:border-tily-green'

const OPTIONS: { every: RecurrenceDraft['every']; label: string }[] = [
  { every: ONCE, label: 'Une fois' },
  { every: RecurrenceEvery.Hour, label: 'Chaque heure' },
  { every: RecurrenceEvery.Day, label: 'Chaque jour' },
  { every: RecurrenceEvery.Week, label: 'Chaque semaine' },
]

export function MissionRecurrenceFields({ value, onChange }: MissionRecurrenceFieldsProps) {
  const handleTime = (event: ChangeEvent<HTMLInputElement>) => onChange({ at: event.target.value })
  const handleDay = (event: ChangeEvent<HTMLSelectElement>) => onChange({ day: Number(event.target.value) })
  const timed = value.every === RecurrenceEvery.Day || value.every === RecurrenceEvery.Week
  return (
    <div className="flex flex-wrap items-center gap-2">
      <div role="radiogroup" aria-label="Relancer la mission" className="flex flex-wrap gap-2">
        {OPTIONS.map((option) => (
          <button
            key={option.every}
            type="button"
            role="radio"
            aria-checked={value.every === option.every}
            className={`${CHOICE} ${value.every === option.every ? 'border-tily-green bg-tily-green-soft text-tily-ink' : 'border-tily-line text-tily-ink-soft hover:bg-tily-green-hover'}`}
            onClick={() => onChange({ every: option.every })}
          >
            {option.label}
          </button>
        ))}
      </div>
      {value.every === RecurrenceEvery.Week && (
        <select aria-label="Jour" className={INPUT} value={value.day} onChange={handleDay}>
          {dayNames().map((name, index) => (
            <option key={name} value={index}>
              le {name}
            </option>
          ))}
        </select>
      )}
      {timed && (
        <label className="flex items-center gap-1 text-[12px] text-tily-ink-soft">
          à
          <input type="time" aria-label="Heure" className={INPUT} value={value.at} onChange={handleTime} />
        </label>
      )}
    </div>
  )
}
