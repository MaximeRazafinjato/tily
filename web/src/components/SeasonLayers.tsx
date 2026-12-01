import { useEffect } from 'react'
import { startSeasonTimers } from '../season/seasonTimers'
import { openWrappedOnce } from '../season/seasonActions'
import { TilyWrapped } from './TilyWrapped'
import { useSeasonStore } from '../store/seasonStore'
import { AdventCalendar } from './AdventCalendar'
import { SleighFlyby } from './SleighFlyby'
import { SnowLayer } from './SnowLayer'

export function SeasonLayers() {
  const calendarOpen = useSeasonStore((store) => store.calendarOpen)
  const active = useSeasonStore((store) => store.season?.active ?? false)
  const wrappedOpen = useSeasonStore((store) => store.wrappedOpen)
  const today = useSeasonStore((store) => store.season?.today)

  useEffect(() => (active ? startSeasonTimers() : undefined), [active])

  useEffect(() => {
    const season = useSeasonStore.getState().season
    if (season) {
      openWrappedOnce(season)
    }
  }, [today])

  if (!active) {
    return null
  }
  return (
    <>
      <SnowLayer />
      <SleighFlyby />
      {calendarOpen && <AdventCalendar />}
      {wrappedOpen && <TilyWrapped />}
    </>
  )
}
