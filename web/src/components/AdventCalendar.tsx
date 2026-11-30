import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type KeyboardEvent, type MouseEvent, type PointerEvent } from 'react'
import type { EventCosmetic } from '../bridge/seasonMessages'
import { CosmeticSlot } from '../companions/cosmetics/cosmeticCatalog'
import { startCosmeticPreview } from '../companions/wardrobePreview'
import { startAdventScene } from '../season/adventScene'
import { closeCalendar, openAdventDoor } from '../season/seasonActions'
import { useSeasonStore } from '../store/seasonStore'
import { keepTabInside } from './focusTrap'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { PANEL_HEADER_BUTTON } from './rightPanelStyles'

const DOOR_ORDER = [13, 7, 21, 2, 18, 10, 5, 23, 15, 9, 1, 20, 17, 3, 11, 24, 6, 14, 8, 19, 4, 12, 22, 16]
const DOOR_COLORS = ['#c0453a', '#3f7a5a', '#d08a3a', '#4a6ab0', '#a8505a', '#2f8a8a']
const RUN_MS = 720
const RUNNER_HUE = 145
const LAYER_Z_INDEX = 40

interface Runner {
  day: number
  from: { x: number; y: number }
  to: { x: number; y: number }
  arrived: boolean
}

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

function Runner({ runner }: { runner: Runner }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const canvas = canvasRef.current
    if (!canvas) {
      return
    }
    const preview = startCosmeticPreview(canvas, CosmeticSlot.Animation, {}, RUNNER_HUE, 'advent-runner')
    preview.setActive(true)
    return () => preview.stop()
  }, [])
  const position = runner.arrived ? runner.to : runner.from
  return <canvas ref={canvasRef} className="tily-advent-runner pointer-events-none absolute size-[54px]" style={{ left: position.x - 27, top: position.y - 46, transitionDuration: `${RUN_MS}ms` }} aria-hidden="true" />
}

export function AdventCalendar() {
  const season = useSeasonStore((store) => store.season)
  const lastDoor = useSeasonStore((store) => store.lastDoor)
  const panelRef = useRef<HTMLElement>(null)
  const sceneRef = useRef<HTMLCanvasElement>(null)
  const boardRef = useRef<HTMLDivElement>(null)
  const [runner, setRunner] = useState<Runner | null>(null)

  useLayoutEffect(() => {
    panelRef.current?.focus({ preventScroll: true })
  }, [])

  useEffect(() => {
    const canvas = sceneRef.current
    return canvas ? startAdventScene(canvas) : undefined
  }, [])

  useEffect(() => {
    if (!runner) {
      return
    }
    if (!runner.arrived) {
      const frame = requestAnimationFrame(() => setRunner({ ...runner, arrived: true }))
      return () => cancelAnimationFrame(frame)
    }
    const timer = setTimeout(() => {
      openAdventDoor(runner.day)
      setRunner(null)
    }, RUN_MS + 60)
    return () => clearTimeout(timer)
  }, [runner])

  if (!season) {
    return null
  }
  const opened = new Set(season.advent.opened.map((door) => door.day))
  const cosmeticOf = (day: number) => season.cosmetics.find((cosmetic) => cosmetic.day === day)
  const handleOpen = (day: number, element: HTMLElement) => {
    const board = boardRef.current
    if (!board || runner || opened.has(day) || day > season.advent.openableUntil) {
      return
    }
    const bounds = board.getBoundingClientRect()
    const door = element.getBoundingClientRect()
    setRunner({ day, from: { x: 24, y: bounds.height - 12 }, to: { x: door.left - bounds.left + door.width / 2, y: door.bottom - bounds.top }, arrived: false })
  }

  return (
    <div className="fixed inset-0 grid place-items-center bg-black/55 backdrop-blur-[2px]" style={{ zIndex: LAYER_Z_INDEX }} onPointerDown={handleBackdrop}>
      <section
        ref={panelRef}
        role="dialog"
        aria-modal="true"
        aria-label="Calendrier de l’Avent"
        tabIndex={-1}
        className="tily-advent flex h-[min(620px,88vh)] w-[min(980px,94vw)] flex-col overflow-hidden rounded-2xl border-[3px] border-[#1a1530] bg-tily-panel shadow-[0_24px_60px_rgba(0,0,0,0.6)] outline-none"
        onPointerDown={keepInside}
        onKeyDown={handleKeyDown}
      >
        <header className="flex shrink-0 items-center gap-3 border-b border-tily-line px-4 py-[9px]">
          <h2 className="text-[15px] font-semibold text-tily-ink">Calendrier de l’Avent</h2>
          <span className="text-[12px] text-tily-muted">{season.event.name}</span>
          <span className="rounded-full bg-tily-green-soft px-2 py-px text-[11px] text-tily-green-deep tabular-nums">{`${opened.size} / 24`}</span>
          <button type="button" className={`${PANEL_HEADER_BUTTON} ml-auto`} aria-label="Fermer" data-tip="Fermer (Échap)" onClick={closeCalendar}>
            <Icon name={IconName.Close} />
          </button>
        </header>
        <div ref={boardRef} className="relative min-h-0 flex-1">
          <canvas ref={sceneRef} className="absolute inset-0 size-full" aria-hidden="true" />
          <div className="absolute inset-x-[9%] top-[5%] bottom-[25%] grid grid-cols-6 grid-rows-4 gap-x-[3.2%] gap-y-[5%]">
            {DOOR_ORDER.map((day, index) => {
              const cosmetic = cosmeticOf(day)
              const isOpen = opened.has(day)
              const openable = !isOpen && day <= season.advent.openableUntil
              const today = openable && day === season.advent.openableUntil
              const fresh = isOpen && lastDoor?.day === day && !lastDoor.alreadyOpened
              const style = { '--tily-door-color': DOOR_COLORS[(day * 5) % DOOR_COLORS.length], '--tily-door-index': index } as CSSProperties
              const tip = isOpen ? (cosmetic ? `${cosmetic.name} — ${cosmetic.description}` : `Case ${day}`) : openable ? `Ouvrir la case ${day}` : `Le ${day} décembre`
              const handleClick = (event: MouseEvent<HTMLButtonElement>) => handleOpen(day, event.currentTarget)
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
                  <span className="tily-advent-leaf absolute inset-0 grid place-items-center rounded-[10px]">
                    <span className="tily-advent-number">{day}</span>
                    {day === 24 && <span className="tily-advent-split" />}
                  </span>
                  {fresh && <span className="tily-advent-burst" aria-hidden="true" />}
                </button>
              )
            })}
          </div>
          {runner && <Runner runner={runner} />}
        </div>
      </section>
    </div>
  )
}
