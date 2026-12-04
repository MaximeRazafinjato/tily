import { useEffect, useLayoutEffect, useRef, useState, type KeyboardEvent, type PointerEvent } from 'react'
import { StatKind, type StatValue } from '../bridge/achievementMessages'
import { CosmeticSlot } from '../companions/cosmetics/cosmeticCatalog'
import { startCosmeticPreview } from '../companions/wardrobePreview'
import { closeWrapped } from '../season/seasonActions'
import { useAchievementStore } from '../store/achievementStore'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useSeasonStore } from '../store/seasonStore'
import { keepTabInside } from './focusTrap'
import { Icon } from './Icon'
import { IconName } from './iconName'

const CARD_MS = 5200
const COUNT_MS = 1400
const LAYER_Z_INDEX = 41
const INK = '#1a1530'

interface WrappedCard {
  title: string
  value: number
  unit: string
  note: string
  format?: (value: number) => string
  background: string
  outfit: { slot: CosmeticSlot; id: string }
}

const formatTokens = (value: number): string => (value >= 1_000_000 ? `${(value / 1_000_000).toFixed(1)} M` : `${Math.round(value / 1000)} k`)

const statOf = (stats: StatValue[], stat: StatKind): number => stats.find((value) => value.stat === stat)?.value ?? 0

const cardsOf = (stats: StatValue[]): WrappedCard[] => [
  { title: 'Tours d’agents menés jusqu’au bout', value: statOf(stats, StatKind.AgentTurns), unit: 'tours', note: `${statOf(stats, StatKind.AgentSessions).toLocaleString('fr-FR')} sessions et ${statOf(stats, StatKind.Subagents).toLocaleString('fr-FR')} sous-agents`, background: 'linear-gradient(160deg, #2a2660, #5a3a8a)', outfit: { slot: CosmeticSlot.Hat, id: 'santaHat' } },
  { title: 'Le plus gros contexte', value: statOf(stats, StatKind.ContextPeak), unit: 'tokens', note: 'Une conversation qui a tout retenu', format: formatTokens, background: 'linear-gradient(160deg, #0f3a4a, #1a6a6a)', outfit: { slot: CosmeticSlot.Face, id: 'whiteBeard' } },
  { title: 'Commits depuis Tily', value: statOf(stats, StatKind.Commits), unit: 'commits', note: `${statOf(stats, StatKind.Pushes).toLocaleString('fr-FR')} push et ${statOf(stats, StatKind.MergeRequests).toLocaleString('fr-FR')} MR/PR`, background: 'linear-gradient(160deg, #3a1f2a, #8a3a3a)', outfit: { slot: CosmeticSlot.Skin, id: 'uglySweater' } },
  { title: 'Meilleure série', value: statOf(stats, StatKind.BestStreak), unit: 'jours d’affilée', note: `${statOf(stats, StatKind.DaysUsed).toLocaleString('fr-FR')} jours avec Tily`, background: 'linear-gradient(160deg, #1f3a2a, #3a7a4a)', outfit: { slot: CosmeticSlot.Trail, id: 'snowflakes' } },
  { title: 'Caresses aux compagnons', value: statOf(stats, StatKind.Pets), unit: 'caresses', note: `${statOf(stats, StatKind.ShinyEncounters).toLocaleString('fr-FR')} chromatiques rencontrés`, background: 'linear-gradient(160deg, #5a2a4a, #a84a7a)', outfit: { slot: CosmeticSlot.Face, id: 'frostyCheeks' } },
  { title: 'Minutes entre minuit et 5 h', value: statOf(stats, StatKind.NightMinutes), unit: 'minutes', note: 'Les agents, eux, ne dorment jamais', background: 'linear-gradient(160deg, #050818, #1a2a5a)', outfit: { slot: CosmeticSlot.Hat, id: 'earmuffs' } },
]

function CardFigure({ outfit }: { outfit: WrappedCard['outfit'] }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const canvas = canvasRef.current
    if (!canvas) {
      return
    }
    const preview = startCosmeticPreview(canvas, outfit.slot, { [outfit.slot]: outfit.id }, 150, `wrapped-${outfit.id}`)
    preview.setActive(true)
    return () => preview.stop()
  }, [outfit.slot, outfit.id])
  return (
    <div className="flex h-[150px] w-[160px] items-end justify-center" aria-hidden="true">
      <canvas ref={canvasRef} className="tily-wrapped-figure size-[80px] origin-bottom" />
    </div>
  )
}

function CountUp({ value, format }: { value: number; format?: (value: number) => string }) {
  const [shown, setShown] = useState(0)
  useEffect(() => {
    let frame = 0
    const started = performance.now()
    const step = (now: number) => {
      const progress = Math.min(1, (now - started) / COUNT_MS)
      setShown(Math.round(value * (1 - (1 - progress) ** 3)))
      if (progress < 1) {
        frame = requestAnimationFrame(step)
      }
    }
    frame = requestAnimationFrame(step)
    return () => cancelAnimationFrame(frame)
  }, [value])
  return <>{format ? format(shown) : shown.toLocaleString('fr-FR')}</>
}

const drawSummary = (cards: WrappedCard[], year: number): HTMLCanvasElement => {
  const canvas = document.createElement('canvas')
  canvas.width = 1080
  canvas.height = 1350
  const context = canvas.getContext('2d')
  if (!context) {
    return canvas
  }
  const gradient = context.createLinearGradient(0, 0, 1080, 1350)
  gradient.addColorStop(0, '#2a2660')
  gradient.addColorStop(1, '#8a3a3a')
  context.fillStyle = gradient
  context.fillRect(0, 0, 1080, 1350)
  context.fillStyle = 'rgba(255, 255, 255, 0.85)'
  for (let flake = 0; flake < 120; flake++) {
    context.beginPath()
    context.arc((flake * 97) % 1080, (flake * 151) % 1350, 2 + (flake % 4), 0, Math.PI * 2)
    context.fill()
  }
  context.textAlign = 'center'
  context.fillStyle = '#ffffff'
  context.font = '900 92px system-ui, sans-serif'
  context.lineWidth = 10
  context.strokeStyle = INK
  context.strokeText(`Tily ${year}`, 540, 170)
  context.fillText(`Tily ${year}`, 540, 170)
  cards.forEach((card, index) => {
    const x = index % 2 ? 790 : 290
    const y = 330 + Math.floor(index / 2) * 320
    context.fillStyle = 'rgba(255, 255, 255, 0.12)'
    context.beginPath()
    context.roundRect(x - 230, y - 70, 460, 260, 36)
    context.fill()
    context.lineWidth = 6
    context.strokeStyle = INK
    context.stroke()
    context.fillStyle = '#ffd84a'
    context.font = '900 84px system-ui, sans-serif'
    context.fillText(card.format ? card.format(card.value) : card.value.toLocaleString('fr-FR'), x, y + 60)
    context.fillStyle = '#ffffff'
    context.font = '600 30px system-ui, sans-serif'
    context.fillText(card.unit, x, y + 110)
    context.font = '400 24px system-ui, sans-serif'
    context.fillText(card.title, x, y + 150)
  })
  return canvas
}

const copySummary = async (cards: WrappedCard[], year: number): Promise<void> => {
  try {
    const summary = drawSummary(cards, year)
    const blob = await new Promise<Blob | null>((resolve) => summary.toBlob(resolve, 'image/png'))
    summary.width = 0
    if (!blob) {
      throw new Error('image')
    }
    await navigator.clipboard.write([new ClipboardItem({ 'image/png': blob })])
    useHostStore.getState().setStatus('🎁 Bilan copié en image dans le presse-papiers')
  } catch {
    useHostStore.getState().setStatus('Impossible de copier le bilan dans le presse-papiers.', StatusLevel.Warning)
  }
}

const handleKeyDown = (event: KeyboardEvent<HTMLElement>, move: (step: number) => void) => {
  if (event.key === 'Escape') {
    event.preventDefault()
    event.stopPropagation()
    closeWrapped()
  } else if (event.key === 'ArrowRight') {
    move(1)
  } else if (event.key === 'ArrowLeft') {
    move(-1)
  } else {
    keepTabInside(event)
  }
}

const keepInside = (event: PointerEvent<HTMLElement>) => event.stopPropagation()

export function TilyWrapped() {
  const stats = useAchievementStore((store) => store.snapshot?.stats ?? [])
  const year = useSeasonStore((store) => store.season?.event.year ?? new Date().getFullYear())
  const panelRef = useRef<HTMLElement>(null)
  const [index, setIndex] = useState(0)
  const cards = cardsOf(stats)
  const total = cards.length + 1
  const move = (step: number) => setIndex((current) => Math.max(0, Math.min(total - 1, current + step)))

  useLayoutEffect(() => {
    panelRef.current?.focus({ preventScroll: true })
  }, [])

  useEffect(() => {
    if (index >= total - 1) {
      return
    }
    const timer = setTimeout(() => setIndex((current) => current + 1), CARD_MS)
    return () => clearTimeout(timer)
  }, [index, total])

  const card = cards[index]
  const handlePrevious = () => move(-1)
  const handleNext = () => move(1)
  const handleCopy = () => void copySummary(cards, year)
  const handleKeys = (event: KeyboardEvent<HTMLElement>) => handleKeyDown(event, move)

  return (
    <div className="fixed inset-0 grid place-items-center bg-black/65 backdrop-blur-[3px]" style={{ zIndex: LAYER_Z_INDEX }} onPointerDown={closeWrapped}>
      <section
        ref={panelRef}
        role="dialog"
        aria-modal="true"
        aria-label={`Bilan Tily ${year}`}
        tabIndex={-1}
        className="relative flex h-[min(620px,90vh)] w-[min(420px,92vw)] flex-col overflow-hidden rounded-[28px] border-[3px] border-[#1a1530] text-white shadow-[0_24px_60px_rgba(0,0,0,0.6)] outline-none"
        style={{ background: card?.background ?? 'linear-gradient(160deg, #2a2660, #8a3a3a)' }}
        onPointerDown={keepInside}
        onKeyDown={handleKeys}
      >
        <div className="tily-wrapped-snow pointer-events-none absolute inset-0" aria-hidden="true" />
        <div className="relative flex gap-1 px-4 pt-4">
          {Array.from({ length: total }, (_, position) => (
            <span key={position} className="h-[4px] flex-1 overflow-hidden rounded-full bg-white/25">
              <span key={`${position}-${index}`} className={`block h-full rounded-full bg-white ${position < index ? 'w-full' : position === index && index < total - 1 ? 'tily-wrapped-progress' : 'w-0'}`} style={{ animationDuration: `${CARD_MS}ms` }} />
            </span>
          ))}
        </div>
        <header className="relative flex items-center px-4 pt-3">
          <span className="text-[13px] font-bold tracking-wide">{`Tily ${year}`}</span>
          <button type="button" className="ml-auto grid size-7 cursor-pointer place-items-center rounded-full hover:bg-white/15" aria-label="Fermer" data-tip="Fermer (Échap)" onClick={closeWrapped}>
            <Icon name={IconName.Close} />
          </button>
        </header>
        {card ? (
          <div key={index} className="tily-wrapped-card relative flex flex-1 flex-col items-center justify-center gap-2 px-6 text-center">
            <CardFigure outfit={card.outfit} />
            <p className="text-[15px] font-semibold opacity-90">{card.title}</p>
            <p className="tily-wrapped-number text-[64px] leading-none font-black">
              <CountUp value={card.value} format={card.format} />
            </p>
            <p className="text-[15px] font-semibold">{card.unit}</p>
            <p className="mt-2 text-[13px] opacity-80">{card.note}</p>
          </div>
        ) : (
          <div key="summary" className="tily-wrapped-card relative flex flex-1 flex-col items-center justify-center gap-3 px-5 text-center">
            <p className="tily-wrapped-number text-[34px] leading-none font-black">Joyeux Noël !</p>
            <div className="grid w-full grid-cols-2 gap-2">
              {cards.map((item) => (
                <div key={item.title} className="rounded-2xl border-2 border-[#1a1530] bg-white/12 px-2 py-3">
                  <p className="text-[24px] leading-none font-black text-[#ffd84a]">{item.format ? item.format(item.value) : item.value.toLocaleString('fr-FR')}</p>
                  <p className="mt-1 text-[11px] opacity-90">{item.unit}</p>
                </div>
              ))}
            </div>
            <button type="button" className="mt-2 cursor-pointer rounded-full border-2 border-[#1a1530] bg-white px-4 py-[7px] text-[13px] font-bold text-[#1a1530] shadow-[0_4px_0_#1a1530] hover:-translate-y-0.5" onClick={handleCopy}>
              Copier en image
            </button>
          </div>
        )}
        <button type="button" className="absolute inset-y-16 left-0 w-1/4 cursor-pointer" aria-label="Carte précédente" onClick={handlePrevious} />
        <button type="button" className="absolute inset-y-16 right-0 w-1/4 cursor-pointer" aria-label="Carte suivante" onClick={handleNext} />
      </section>
    </div>
  )
}
