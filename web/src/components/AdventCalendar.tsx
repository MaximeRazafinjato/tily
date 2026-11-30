import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type KeyboardEvent, type PointerEvent } from 'react'
import type { EventCosmetic } from '../bridge/seasonMessages'
import { startCosmeticPreview } from '../companions/wardrobePreview'
import { startCalendarScene } from '../season/calendarScene'
import { AdventBaubleArt } from './AdventBaubleArt'
import { AdventTree } from './AdventTree'
import { closeCalendar, openAdventDoor, openWrapped, wrappedAvailable } from '../season/seasonActions'
import { useSeasonStore } from '../store/seasonStore'
import { keepTabInside } from './focusTrap'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { PANEL_HEADER_BUTTON } from './rightPanelStyles'

const BAUBLE_ORDER = [24, 13, 7, 21, 2, 18, 10, 5, 23, 15, 9, 1, 20, 17, 3, 11, 6, 14, 8, 19, 4, 12, 22, 16]
const BAUBLE_COLORS = ['#d0473d', '#3f8a60', '#e09a3a', '#4f7fc0', '#b0506a', '#2f9a92']
const GOLD_BAUBLE = '#e8b830'
const TREE_ROWS = [1, 2, 3, 5, 6, 7]
const TREE_UNIT_CQH = 96 / 220
const BAUBLE_CQH = 10
const BIG_BAUBLE_CQH = 12.5

const baubleSpot = (index: number): CSSProperties => {
  let row = 0
  let rest = index
  while (rest >= TREE_ROWS[row]) {
    rest -= TREE_ROWS[row]
    row++
  }
  const count = TREE_ROWS[row]
  const top = 24 + row * 12
  const treeY = ((top - 2) / 96) * 220
  const half = (treeY - 18) * (100 / 178) * 0.82
  const offset = count === 1 ? 0 : (rest / (count - 1) - 0.5) * 2 * half
  return { left: `calc(50% + ${offset * TREE_UNIT_CQH}cqh)`, top: `${top}%` }
}
const PRIZE_HUE = 145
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

function BaublePrize({ cosmetic, active }: { cosmetic: EventCosmetic; active: boolean }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const previewRef = useRef<ReturnType<typeof startCosmeticPreview> | null>(null)
  useEffect(() => {
    const canvas = canvasRef.current
    if (!canvas) {
      return
    }
    const preview = startCosmeticPreview(canvas, cosmetic.slot, { [cosmetic.slot]: cosmetic.id }, PRIZE_HUE + cosmetic.id.length * 17, cosmetic.id)
    previewRef.current = preview
    return () => preview.stop()
  }, [cosmetic.slot, cosmetic.id])
  useEffect(() => previewRef.current?.setActive(active), [active])
  return (
    <span className="tily-advent-prize absolute inset-[6%] overflow-hidden rounded-full bg-[#1a1530]">
      <canvas ref={canvasRef} className="absolute inset-0 size-full" aria-hidden="true" />
    </span>
  )
}

export function AdventCalendar() {
  const season = useSeasonStore((store) => store.season)
  const lastDoor = useSeasonStore((store) => store.lastDoor)
  const panelRef = useRef<HTMLElement>(null)
  const sceneRef = useRef<HTMLCanvasElement>(null)
  const [hovered, setHovered] = useState<number | null>(null)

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
          <div className="absolute inset-0 [container-type:size]">
            <AdventTree />
            {BAUBLE_ORDER.map((day, index) => {
              const cosmetic = cosmeticOf(day)
              const isOpen = opened.has(day)
              const openable = !isOpen && day <= season.advent.openableUntil
              const today = openable && day === season.advent.openableUntil
              const fresh = isOpen && lastDoor?.day === day && !lastDoor.alreadyOpened
              const size = day === 24 ? BIG_BAUBLE_CQH : BAUBLE_CQH
              const style = { ...baubleSpot(index), width: `${size}cqh`, height: `${size}cqh`, '--tily-door-index': index } as CSSProperties
              const tip = isOpen ? (cosmetic ? `${cosmetic.name} — ${cosmetic.description}` : `Case ${day}`) : openable ? `Ouvrir la case ${day}` : `Le ${day} décembre`
              const handleClick = () => handleOpen(day)
              const handleEnter = () => setHovered(day)
              const handleLeave = () => setHovered((current) => (current === day ? null : current))
              return (
                <button
                  key={day}
                  type="button"
                  aria-disabled={!openable}
                  aria-label={isOpen ? `Case ${day}, ouverte` : `Case ${day}`}
                  data-tip={tip}
                  data-state={isOpen ? 'open' : openable ? 'ready' : 'locked'}
                  data-today={today || undefined}
                  className="tily-advent-bauble absolute -translate-x-1/2 -translate-y-1/2 cursor-pointer rounded-full focus-visible:outline-2 focus-visible:outline-tily-focus aria-disabled:cursor-default"
                  style={style}
                  onClick={handleClick}
                  onPointerEnter={handleEnter}
                  onPointerLeave={handleLeave}
                >
                  {isOpen && cosmetic && <BaublePrize cosmetic={cosmetic} active={hovered === day} />}
                  <span className="tily-advent-cover absolute inset-0">
                    <AdventBaubleArt day={day} color={day === 24 ? GOLD_BAUBLE : BAUBLE_COLORS[(day * 5) % BAUBLE_COLORS.length]} />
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
