import { useEffect, useLayoutEffect, useRef, type CSSProperties, type KeyboardEvent, type PointerEvent } from 'react'
import type { EventCosmetic } from '../bridge/seasonMessages'
import { startCosmeticPreview } from '../companions/wardrobePreview'
import { startCalendarScene } from '../season/calendarScene'
import { AdventDoorArt } from './AdventDoorArt'
import { closeCalendar, openAdventDoor, openWrapped, wrappedAvailable } from '../season/seasonActions'
import { useSeasonStore } from '../store/seasonStore'
import { keepTabInside } from './focusTrap'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { PANEL_HEADER_BUTTON } from './rightPanelStyles'

const DOOR_ORDER = [13, 7, 21, 2, 18, 10, 5, 23, 15, 9, 1, 20, 17, 3, 11, 24, 6, 14, 8, 19, 4, 12, 22, 16]
const DOOR_COLORS: [string, string][] = [
  ['#d0473d', '#b23a32'],
  ['#3f8a60', '#33724f'],
  ['#e09a3a', '#c4822c'],
  ['#4f7fc0', '#416aa2'],
  ['#b0506a', '#94425a'],
  ['#2f9a92', '#28807a'],
]
const GOLD_DOOR: [string, string] = ['#e8b830', '#c99a20']
const RUNNER_HUE = 145
const LAYER_Z_INDEX = 40

const handleBackdrop = () => closeCalendar()

const keepInside = (event: PointerEvent<HTMLElement>) => event.stopPropagation()

const handleKeyDown = (event: KeyboardEvent<HTMLElement>) => {
  if (event.key === 'Escape') {
    event.preventDefault()
    event.stopPropagation()
    closeCalendar()
    return
  }
  keepTabInside(event)
}

function DoorPrize({ cosmetic }: { cosmetic: EventCosmetic }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const canvas = canvasRef.current
    if (!canvas) {
      return
    }
    const preview = startCosmeticPreview(canvas, cosmetic.slot, { [cosmetic.slot]: cosmetic.id }, RUNNER_HUE + cosmetic.id.length * 17, cosmetic.id)
    preview.setActive(true)
    return () => preview.stop()
  }, [cosmetic.slot, cosmetic.id])
  return (
    <span className="tily-advent-prize absolute inset-[3px] flex flex-col items-center justify-end overflow-hidden rounded-[7px] bg-[#1a1530]">
      <canvas ref={canvasRef} className="absolute inset-0 size-full" aria-hidden="true" />
      <span className="relative mb-[3px] max-w-full truncate rounded-full bg-black/45 px-[6px] text-[9.5px] leading-[14px] text-white">{cosmetic.name}</span>
    </span>
  )
}

export function AdventCalendar() {
  const season = useSeasonStore((store) => store.season)
  const lastDoor = useSeasonStore((store) => store.lastDoor)
  const panelRef = useRef<HTMLElement>(null)
  const sceneRef = useRef<HTMLCanvasElement>(null)

  useLayoutEffect(() => {
    panelRef.current?.focus({ preventScroll: true })
  }, [])

  useEffect(() => {
    const canvas = sceneRef.current
    return canvas ? startCalendarScene(canvas) : undefined
  }, [])

  if (!season) {
    return null
  }
  const opened = new Set(season.advent.opened.map((door) => door.day))
  const cosmeticOf = (day: number) => season.cosmetics.find((cosmetic) => cosmetic.day === day)
  const handleOpen = (day: number) => {
    if (!opened.has(day) && day <= season.advent.openableUntil) {
      openAdventDoor(day)
    }
  }

  return (
    <div className="fixed inset-0 grid place-items-center bg-black/60" style={{ zIndex: LAYER_Z_INDEX }} onPointerDown={handleBackdrop}>
      <section
        ref={panelRef}
        role="dialog"
        aria-modal="true"
        aria-label="Calendrier de l’Avent"
        tabIndex={-1}
        className="tily-advent flex h-[min(620px,88vh)] w-[min(980px,94vw)] flex-col overflow-hidden rounded-2xl border-[3px] border-[#1a1530] bg-[#0b0f24] shadow-[0_24px_60px_rgba(0,0,0,0.6)] outline-none"
        onPointerDown={keepInside}
        onKeyDown={handleKeyDown}
      >
        <header className="flex shrink-0 items-center gap-3 border-b border-tily-line px-4 py-[9px]">
          <h2 className="text-[15px] font-semibold text-tily-ink">Calendrier de l’Avent</h2>
          <span className="text-[12px] text-tily-muted">{season.event.name}</span>
          <span className="rounded-full bg-tily-green-soft px-2 py-px text-[11px] text-tily-green-deep tabular-nums">{`${opened.size} / 24`}</span>
          {wrappedAvailable(season) && (
            <button type="button" className="ml-auto cursor-pointer rounded-full border-2 border-[#1a1530] bg-[#ffd84a] px-3 py-[2px] text-[12px] font-bold text-[#1a1530] shadow-[0_3px_0_#1a1530] hover:-translate-y-px" onClick={openWrapped}>
              Bilan
            </button>
          )}
          <button type="button" className={`${PANEL_HEADER_BUTTON} ${wrappedAvailable(season) ? '' : 'ml-auto'}`} aria-label="Fermer" data-tip="Fermer (Échap)" onClick={closeCalendar}>
            <Icon name={IconName.Close} />
          </button>
        </header>
        <div className="relative min-h-0 flex-1">
          <canvas ref={sceneRef} className="absolute inset-0 size-full" aria-hidden="true" />
          <div className="absolute inset-x-[5%] top-[7%] bottom-[30%] grid grid-cols-8 grid-rows-3 gap-x-[2.2%] gap-y-[6%]">
            {DOOR_ORDER.map((day, index) => {
              const cosmetic = cosmeticOf(day)
              const isOpen = opened.has(day)
              const openable = !isOpen && day <= season.advent.openableUntil
              const today = openable && day === season.advent.openableUntil
              const fresh = isOpen && lastDoor?.day === day && !lastDoor.alreadyOpened
              const [color, panel] = day === 24 ? GOLD_DOOR : DOOR_COLORS[(day * 5) % DOOR_COLORS.length]
              const style = { '--tily-door-index': index } as CSSProperties
              const tip = isOpen ? (cosmetic ? `${cosmetic.name} — ${cosmetic.description}` : `Case ${day}`) : openable ? `Ouvrir la case ${day}` : `Le ${day} décembre`
              const handleClick = () => handleOpen(day)
              return (
                <button
                  key={day}
                  type="button"
                  aria-disabled={!openable}
                  aria-label={isOpen ? `Case ${day}, ouverte` : `Case ${day}`}
                  data-tip={tip}
                  data-state={isOpen ? 'open' : openable ? 'ready' : 'locked'}
                  data-today={today || undefined}
                  data-big={day === 24 || undefined}
                  data-shape={day % 3}
                  className="tily-advent-door relative cursor-pointer rounded-[10px] [perspective:600px] focus-visible:outline-2 focus-visible:outline-tily-focus aria-disabled:cursor-default"
                  style={style}
                  onClick={handleClick}
                >
                  {isOpen && cosmetic && <DoorPrize cosmetic={cosmetic} />}
                  <span className="tily-advent-leaf absolute inset-0">
                    <AdventDoorArt day={day} color={color} panel={panel} shape={day % 3} />
                  </span>
                  {fresh && <span className="tily-advent-burst" aria-hidden="true" />}
                </button>
              )
            })}
          </div>
        </div>
      </section>
    </div>
  )
}
