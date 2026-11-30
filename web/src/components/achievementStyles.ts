import { CosmeticTier } from '../companions/cosmetics/cosmeticCatalog'

export const TIER_DOT: Record<CosmeticTier, string> = {
  [CosmeticTier.Common]: 'bg-tily-tier-common',
  [CosmeticTier.Rare]: 'bg-tily-tier-rare',
  [CosmeticTier.Legendary]: 'bg-tily-tier-legendary shadow-[0_0_6px_var(--color-tily-tier-legendary)]',
}

export const TIER_PLURAL_LABELS: Record<CosmeticTier, string> = {
  [CosmeticTier.Common]: 'Communs',
  [CosmeticTier.Rare]: 'Rares',
  [CosmeticTier.Legendary]: 'Légendaires',
}

export const FILTER_CHIP = 'flex cursor-pointer items-center gap-1.5 rounded-full border px-2.5 py-1 text-[11px] transition-colors aria-pressed:border-tily-green/60 aria-pressed:bg-tily-green-soft aria-pressed:text-tily-green-deep border-tily-line text-tily-ink-soft hover:bg-tily-green-hover'
