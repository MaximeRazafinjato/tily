import { useEffect } from 'react'
import { startSeasonTimers } from '../season/seasonTimers'
import { useSeasonStore } from '../store/seasonStore'
import { AdventCalendar } from './AdventCalendar'
import { SleighFlyby } from './SleighFlyby'
import { SnowLayer } from './SnowLayer'

export function SeasonLayers() {
  const calendarOpen = useSeasonStore((store) => store.calendarOpen)
  const active = useSeasonStore((store) => store.season?.active ?? false)

  useEffect(() => (active ? startSeasonTimers() : undefined), [active])

  if (!active) {
    return null
  }
  return (
    <>
      <SnowLayer />
      <SleighFlyby />
      {calendarOpen && <AdventCalendar />}
    </>
  )
}
