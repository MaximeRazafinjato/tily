const INVISIBLE_CHARACTER = /[\p{Cc}\p{Cf}\p{Zl}\p{Zp}\uD800-\uDFFF]/gu
const TAB_CHARACTER = '\t'
const VISIBLE_TAB = '→'
const LINE_BREAK = '\n'
const ELLIPSIS = '…'

const codePointLabel = (character: string): string => `⟨U+${(character.codePointAt(0) ?? 0).toString(16).toUpperCase().padStart(4, '0')}⟩`

const truncated = (text: string, max: number | undefined): string => {
  if (max === undefined) {
    return text
  }
  const characters = Array.from(text)
  return characters.length <= max ? text : `${characters.slice(0, max).join('')}${ELLIPSIS}`
}

export const syncVisibleText = (text: string, max?: number): string =>
  truncated(text, max).replace(INVISIBLE_CHARACTER, (character) => (character === TAB_CHARACTER ? VISIBLE_TAB : codePointLabel(character)))

export const syncVisibleLines = (text: string, max?: number): string =>
  truncated(text, max)
    .split(LINE_BREAK)
    .map((line) => syncVisibleText(line))
    .join(LINE_BREAK)
