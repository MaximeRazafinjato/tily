import type { CompanionOutfit } from '../bridge/appearanceMessages'
import type { EventCosmetic } from '../bridge/seasonMessages'
import { WARDROBE } from '../companions/cosmetics/cosmeticCatalog'
import { wearCosmetic } from '../companions/wardrobeActions'
import { useSeasonStore } from '../store/seasonStore'
import { CompanionWardrobeTile } from './CompanionWardrobeTile'

interface CompanionWardrobeEventsProps {
  cosmetics: EventCosmetic[]
  outfit: CompanionOutfit | undefined
  hue: number
  seed: string
  entering: boolean
  onTry: (id: string) => void
}

const EVENT_NAMES: Record<string, string> = { noel: 'Noël' }

const dateOf = (iso: string): string => new Date(iso).toLocaleDateString('fr-FR', { day: 'numeric', month: 'long', year: 'numeric' })

const withDate = (cosmetic: EventCosmetic): EventCosmetic => (cosmetic.obtainedAt ? { ...cosmetic, description: `${cosmetic.description} Obtenu le ${dateOf(cosmetic.obtainedAt)}.` } : cosmetic)

const lockTipOf = (cosmetic: EventCosmetic): string =>
  cosmetic.day ? `Verrouillé — case ${cosmetic.day} du calendrier de l’Avent` : 'Verrouillé — dans un cadeau du traîneau du Père Noël'

export function CompanionWardrobeEvents({ cosmetics, outfit, hue, seed, entering, onTry }: CompanionWardrobeEventsProps) {
  const currentYear = useSeasonStore((store) => store.season?.event.year)
  const groups = [...new Set(cosmetics.map((cosmetic) => `${cosmetic.event}:${cosmetic.eventYear ?? currentYear ?? ''}`))].sort().reverse()

  return (
    <div className="min-w-0 overflow-y-auto px-3 py-[10px]">
      {groups.map((group) => {
        const [event, year] = group.split(':')
        const inGroup = cosmetics.filter((cosmetic) => `${cosmetic.event}:${cosmetic.eventYear ?? currentYear ?? ''}` === group)
        return (
          <section key={group} className="mb-3">
            <h3 className="mb-[9px] flex items-baseline gap-2 text-[13px] font-semibold text-tily-ink">
              {`${EVENT_NAMES[event] ?? event} ${year}`}
              <span className="text-[11px] font-normal text-tily-muted">{`${inGroup.filter((cosmetic) => !cosmetic.locked).length} / ${inGroup.length}`}</span>
            </h3>
            {WARDROBE.map(({ slot, name }) => {
              const items = inGroup.filter((cosmetic) => cosmetic.slot === slot)
              if (items.length === 0) {
                return null
              }
              const handleWear = (id: string) => wearCosmetic(slot, id)
              return (
                <div key={slot} className="mb-[10px]">
                  <h4 className="mb-[6px] text-[11px] text-tily-muted">{name}</h4>
                  <div className="grid grid-cols-5 gap-[6px]">
                    {items.map((cosmetic, index) => (
                      <CompanionWardrobeTile
                        key={cosmetic.id}
                        slot={slot}
                        item={withDate(cosmetic)}
                        index={index}
                        entering={entering}
                        hue={hue}
                        seed={seed}
                        worn={outfit?.[slot] === cosmetic.id}
                        achievement={undefined}
                        lockTip={cosmetic.locked ? lockTipOf(cosmetic) : undefined}
                        onWear={handleWear}
                        onTry={onTry}
                      />
                    ))}
                  </div>
                </div>
              )
            })}
          </section>
        )
      })}
    </div>
  )
}
