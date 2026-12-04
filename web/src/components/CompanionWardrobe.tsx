import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties } from 'react'
import { markAchievementSeen, wearableOutfit } from '../achievements/achievementActions'
import { CosmeticSlot, WARDROBE, WARDROBE_SIZE } from '../companions/cosmetics/cosmeticCatalog'
import { closeWardrobe, removeCosmetic, undress, wearCosmetic } from '../companions/wardrobeActions'
import { useAchievementStore } from '../store/achievementStore'
import { useSeasonStore } from '../store/seasonStore'
import { CompanionWardrobeEvents } from './CompanionWardrobeEvents'
import { useAppearanceStore } from '../store/appearanceStore'
import { useWardrobeStore, type WardrobeTarget } from '../store/wardrobeStore'
import { CompanionWardrobeTile } from './CompanionWardrobeTile'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { GIT_SECONDARY, PANEL_HEADER_BUTTON } from './rightPanelStyles'

const PANEL_WIDTH = 460
const PANEL_HEIGHT = 380
const EDGE_PX = 8
const GAP_PX = 18
const GROWN_RADIUS = 1.8
const LAYER_ABOVE_COMPANIONS = 26

const placementOf = ({ anchor }: WardrobeTarget): { left: number; top: number; from: number } => {
  const reach = anchor.radius * GROWN_RADIUS * 1.3 + GAP_PX
  const onLeft = anchor.x > innerWidth / 2
  const wanted = onLeft ? anchor.x - reach - PANEL_WIDTH : anchor.x + reach
  return {
    left: Math.max(EDGE_PX, Math.min(wanted, innerWidth - PANEL_WIDTH - EDGE_PX)),
    top: Math.max(EDGE_PX, Math.min(anchor.y - PANEL_HEIGHT, innerHeight - PANEL_HEIGHT - EDGE_PX)),
    from: onLeft ? -36 : 36,
  }
}

const handleSlot = (slot: CosmeticSlot) => useWardrobeStore.getState().selectSlot(slot)
const handleEvents = () => useWardrobeStore.getState().selectEvents()
const handleTry = (id: string) => useWardrobeStore.getState().tryOn(id)
const handleStopTrying = () => useWardrobeStore.getState().tryOn(null)

export function CompanionWardrobe() {
  const target = useWardrobeStore((store) => store.target)
  const slot = useWardrobeStore((store) => store.slot)
  const events = useWardrobeStore((store) => store.events)
  const eventCosmetics = useSeasonStore((store) => store.season?.cosmetics)
  const stored = useAppearanceStore((store) => (target ? Object.values(store.projects).find((folder) => (folder.project ?? folder.path) === target.project)?.outfit : undefined))
  const snapshot = useAchievementStore((store) => store.snapshot)
  const panelRef = useRef<HTMLElement>(null)
  const [firstSlot] = useState(slot)
  const [switched, setSwitched] = useState(false)

  useLayoutEffect(() => {
    panelRef.current?.focus({ preventScroll: true })
  }, [])

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault()
        event.stopPropagation()
        closeWardrobe()
      }
    }
    const handlePointerDown = (event: PointerEvent) => {
      if (!panelRef.current?.contains(event.target as Node)) {
        closeWardrobe()
      }
    }
    document.addEventListener('keydown', handleKeyDown, true)
    document.addEventListener('pointerdown', handlePointerDown)
    return () => {
      document.removeEventListener('keydown', handleKeyDown, true)
      document.removeEventListener('pointerdown', handlePointerDown)
    }
  }, [])

  if (!target) {
    return null
  }
  const category = WARDROBE.find((candidate) => candidate.slot === slot) ?? WARDROBE[0]
  const { left, top, from } = placementOf(target)
  if (!switched && (slot !== firstSlot || events)) {
    setSwitched(true)
  }
  const outfit = stored ? wearableOutfit(stored) : undefined
  const achievementOf = (slotOfItem: CosmeticSlot, id: string) => snapshot?.achievements.find(({ reward }) => reward.slot === slotOfItem && reward.id === id)
  const lockedCount = snapshot?.achievements.filter((achievement) => achievement.locked).length ?? 0
  const handleWear = (id: string) => wearCosmetic(category.slot, id)
  const handleTryItem = (id: string) => {
    handleTry(id)
    markAchievementSeen(achievementOf(category.slot, id))
  }
  const handleRemove = () => {
    if (!events) {
      removeCosmetic(category.slot)
    }
  }

  return (
    <section
      ref={panelRef}
      role="region"
      aria-label="Garde-robe"
      tabIndex={-1}
      className="tily-wardrobe fixed flex flex-col overflow-hidden rounded-xl border border-tily-green/35 bg-tily-panel/95 shadow-[0_20px_50px_rgba(0,0,0,0.55)] outline-none"
      style={{ left, top, width: PANEL_WIDTH, height: PANEL_HEIGHT, zIndex: LAYER_ABOVE_COMPANIONS, '--tily-wardrobe-from': `${from}px` } as CSSProperties}
    >
      <header className="flex shrink-0 items-center gap-[10px] border-b border-tily-line px-[14px] py-[10px]">
        <h2 className="text-[14px] font-semibold text-tily-ink">Garde-robe</h2>
        <span className="truncate text-[12px] text-tily-muted">{target.name}</span>
        {snapshot?.enabled && <span className="shrink-0 rounded-full bg-tily-green-soft px-2 py-px text-[11px] text-tily-green-deep" data-tip="Cosmétiques débloqués par les succès (Paramètres › Stats et Succès)">{`${WARDROBE_SIZE - lockedCount} / ${WARDROBE_SIZE}`}</span>}
        <button type="button" className={`${PANEL_HEADER_BUTTON} ml-auto`} aria-label="Fermer" data-tip="Fermer (Échap)" onClick={closeWardrobe}>
          <Icon name={IconName.Close} />
        </button>
      </header>
      <div className="grid min-h-0 flex-1 grid-cols-[136px_1fr]">
        <nav className="flex min-h-0 flex-col gap-[2px] overflow-y-auto border-r border-tily-line p-[6px] [scrollbar-width:none]" aria-label="Catégories">
          {WARDROBE.map((candidate, index) => {
            const worn = outfit?.[candidate.slot]
            const fresh = candidate.items.some((item) => achievementOf(candidate.slot, item.id)?.unseen)
            const handleSelect = () => handleSlot(candidate.slot)
            return (
              <button
                key={candidate.slot}
                type="button"
                aria-current={!events && candidate.slot === slot}
                className="relative flex cursor-pointer items-center gap-2 rounded-md px-2 py-[6px] text-left text-tily-ink-soft transition-colors hover:bg-tily-green-hover aria-[current=true]:bg-tily-green-soft aria-[current=true]:text-tily-ink"
                onClick={handleSelect}
              >
                <span className="grid size-5 shrink-0 place-items-center rounded-full bg-tily-green-soft text-[11px] text-tily-green-deep">{index + 1}</span>
                {fresh && <span className="absolute top-[5px] right-[6px] size-[7px] rounded-full bg-tily-tier-legendary" data-tip="Nouveau cosmétique" />}
                <span className="min-w-0">
                  <span className="block text-[12px] font-semibold">{candidate.name}</span>
                  <span className="block truncate text-[10.5px] text-tily-muted">{candidate.items.find((item) => item.id === worn)?.name ?? '—'}</span>
                </span>
              </button>
            )
          })}
          {eventCosmetics && eventCosmetics.length > 0 && (
            <button
              type="button"
              aria-current={events}
              className="mt-[6px] flex cursor-pointer items-center gap-2 rounded-md border-t border-tily-line px-2 pt-[9px] pb-[6px] text-left text-tily-ink-soft transition-colors hover:bg-tily-green-hover aria-[current=true]:bg-tily-green-soft aria-[current=true]:text-tily-ink"
              data-tip="Cosmétiques gagnés pendant les événements"
              onClick={handleEvents}
            >
              <span className="grid size-5 shrink-0 place-items-center rounded-full bg-tily-green-soft text-[11px] text-tily-green-deep">✦</span>
              <span className="min-w-0">
                <span className="block text-[12px] font-semibold">Événements</span>
                <span className="block truncate text-[10.5px] text-tily-muted">{`${eventCosmetics.filter((cosmetic) => !cosmetic.locked).length} / ${eventCosmetics.length}`}</span>
              </span>
            </button>
          )}
        </nav>
        {events && eventCosmetics ? (
          <CompanionWardrobeEvents cosmetics={eventCosmetics} outfit={outfit} hue={target.hue} seed={target.paneId} entering={!switched} onTry={handleTry} />
        ) : (
        <div className="min-w-0 overflow-y-auto px-3 py-[10px]">
          <h3 className="mb-[9px] text-[13px] font-semibold text-tily-ink">{category.name}</h3>
          <div key={category.slot} className="grid grid-cols-5 gap-[6px]" onPointerLeave={handleStopTrying}>
            {category.items.map((item, index) => (
              <CompanionWardrobeTile key={item.id} slot={category.slot} item={item} index={index} entering={!switched} hue={target.hue} seed={target.paneId} worn={outfit?.[category.slot] === item.id} achievement={achievementOf(category.slot, item.id)} onWear={handleWear} onTry={handleTryItem} />
            ))}
          </div>
        </div>
        )}
      </div>
      <footer className="flex shrink-0 items-center justify-end gap-[6px] border-t border-tily-line px-3 py-2">
        <button type="button" className={GIT_SECONDARY} onClick={handleRemove}>
          Retirer
        </button>
        <button type="button" className={GIT_SECONDARY} onClick={undress}>
          Tout retirer
        </button>
      </footer>
    </section>
  )
}
