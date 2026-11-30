import { useSeasonStore } from '../store/seasonStore'
import { AdventCalendar } from './AdventCalendar'
import { SleighFlyby } from './SleighFlyby'

export function SeasonLayers() {
  const calendarOpen = useSeasonStore((store) => store.calendarOpen)
  const active = useSeasonStore((store) => store.season?.active ?? false)
  if (!active) {
    return null
  }
  return (
    <>
      <SleighFlyby />
      {calendarOpen && <AdventCalendar />}
    </>
  )
}
