import type { CSSProperties } from 'react'

const RULE_ALPHA = '80'

export const GROUP_TITLE = 'truncate text-[11px] font-semibold tracking-[0.06em] uppercase'

export const groupTitleClass = (color: string | undefined): string => `${GROUP_TITLE} ${color ? '' : 'text-tily-muted'}`

export const groupTitleStyle = (color: string | undefined): CSSProperties | undefined => (color ? { color } : undefined)

export const groupRuleClass = (color: string | undefined): string => `h-px min-w-[12px] flex-1 ${color ? '' : 'bg-tily-line'}`

export const groupRuleStyle = (color: string | undefined): CSSProperties | undefined => (color ? { backgroundColor: `${color}${RULE_ALPHA}` } : undefined)

export const workspaceCountLabel = (count: number): string => (count === 1 ? '1 workspace' : `${count} workspaces`)
