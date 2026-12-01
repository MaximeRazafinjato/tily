import { memo, useEffect, useRef, type CSSProperties } from 'react'
import type { Achievement } from '../bridge/achievementMessages'
import { TIER_LABELS, type CosmeticEntry, type CosmeticSlot } from '../companions/cosmetics/cosmeticCatalog'
import { startCosmeticPreview, type CosmeticPreview } from '../companions/wardrobePreview'
import { Icon } from './Icon'
import { IconName } from './iconName'

interface CompanionWardrobeTileProps {
  slot: CosmeticSlot
  item: CosmeticEntry
  index: number
  entering: boolean
  hue: number
  seed: string
  worn: boolean
  achievement: Achievement | undefined
  lockTip?: string
  onWear: (id: string) => void
  onTry: (id: string) => void
}

const lockTipOf = ({ name, description, progress, goal }: Achievement): string => `Verrouillé — succès « ${name} » : ${description} (${progress.toLocaleString('fr-FR')} / ${goal.toLocaleString('fr-FR')})`

const OPEN_DELAY_MS = 415
const STAGGER_MS = 21

const TIER_DOT: Record<string, string> = {
  common: 'bg-tily-tier-common',
  rare: 'bg-tily-tier-rare',
  legendary: 'bg-tily-tier-legendary shadow-[0_0_6px_var(--color-tily-tier-legendary)]',
}

export const CompanionWardrobeTile = memo(function CompanionWardrobeTile({ slot, item, index, entering, hue, seed, worn, achievement, lockTip, onWear, onTry }: CompanionWardrobeTileProps) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const previewRef = useRef<CosmeticPreview | null>(null)

  useEffect(() => {
    const canvas = canvasRef.current
    if (!canvas) {
      return
    }
    const timer = setTimeout(() => {
      previewRef.current = startCosmeticPreview(canvas, slot, { [slot]: item.id }, hue, seed)
    }, entering ? OPEN_DELAY_MS + index * STAGGER_MS : 0)
    return () => {
      clearTimeout(timer)
      previewRef.current?.stop()
      previewRef.current = null
    }
  }, [slot, item.id, hue, seed, entering, index])

  const handleClick = () => onWear(item.id)
  const handleTry = () => {
    onTry(item.id)
    previewRef.current?.setActive(true)
  }
  const handleRest = () => previewRef.current?.setActive(false)
  const style = { '--tily-wardrobe-index': index } as CSSProperties
  const locked = achievement?.locked ?? lockTip !== undefined
  const unseen = !locked && (achievement?.unseen ?? false)
  const tip = `${item.name} · ${TIER_LABELS[item.tier]} — ${locked && achievement ? lockTipOf(achievement) : (lockTip ?? item.description)}`

  return (
    <button
      type="button"
      aria-pressed={worn}
      aria-disabled={locked}
      data-tip={tip}
      data-tier={item.tier}
      className={`tily-wardrobe-tile ${entering ? 'tily-wardrobe-tile-enter' : ''} relative cursor-pointer overflow-hidden rounded-lg border bg-tily-terminal text-left transition-[transform,border-color,box-shadow] duration-200 hover:-translate-y-0.5 focus-visible:outline-2 focus-visible:outline-tily-focus ${locked ? 'border-tily-line' : worn ? 'border-tily-green shadow-[0_0_0_1px_var(--color-tily-green)]' : item.tier === 'legendary' ? 'border-tily-tier-legendary/50' : 'border-tily-line hover:border-tily-muted'}`}
      style={style}
      onClick={handleClick}
      onPointerEnter={handleTry}
      onPointerLeave={handleRest}
      onFocus={handleTry}
      onBlur={handleRest}
    >
      <span className="relative block h-[66px]">
        <canvas ref={canvasRef} className={`absolute inset-0 size-full ${locked ? 'opacity-45 grayscale' : ''}`} aria-hidden="true" />
        <span className={`absolute top-1 left-1 size-[7px] rounded-full ${TIER_DOT[item.tier]}`} />
        {locked && (
          <span className="absolute right-[3px] bottom-[3px] grid size-[16px] place-items-center rounded-full bg-tily-panel text-tily-muted">
            <Icon name={IconName.Lock} size={10} />
          </span>
        )}
        {unseen && <span className="absolute top-[3px] right-[3px] rounded-full bg-tily-tier-legendary px-[3px] text-[7.5px] leading-[10px] font-bold text-tily-paper">New</span>}
        {worn && <span className="absolute top-[3px] right-[3px] grid size-[14px] place-items-center rounded-full bg-tily-green text-[9px] font-bold text-tily-paper">✓</span>}
      </span>
      <span className={`block truncate bg-tily-panel px-1 py-[3px] text-center text-[10px] ${locked ? 'text-tily-muted' : 'text-tily-ink-soft'}`}>{item.name}</span>
    </button>
  )
})
