const LINE_ANCHOR = /^L(\d+)$/
const HIGHLIGHT = 'tily-preview-line'
const NEWLINE = '\n'

export const lineAnchor = (line: number): string => `L${line}`

export const lineOfAnchor = (anchor: string | null): number | null => {
  const match = anchor ? LINE_ANCHOR.exec(anchor) : null
  return match ? Number(match[1]) : null
}

const lineRange = (root: HTMLElement, line: number): Range | null => {
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT)
  const range = document.createRange()
  let current = 1
  let started = line === 1
  if (started) {
    range.setStart(root, 0)
  }
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const text = node.textContent ?? ''
    for (let index = text.indexOf(NEWLINE); index !== -1; index = text.indexOf(NEWLINE, index + 1)) {
      if (started) {
        range.setEnd(node, index)
        return range
      }
      current++
      if (current === line) {
        range.setStart(node, index + 1)
        started = true
      }
    }
  }
  if (!started) {
    return null
  }
  range.setEnd(root, root.childNodes.length)
  return range
}

export const clearLineHighlight = (): void => {
  CSS.highlights?.delete(HIGHLIGHT)
}

export const showLine = (body: HTMLElement, line: number): boolean => {
  const text = body.querySelector<HTMLElement>('pre')
  const range = text ? lineRange(text, line) : null
  if (!range) {
    return false
  }
  const rect = range.getBoundingClientRect()
  body.scrollTop += rect.top - body.getBoundingClientRect().top - body.clientHeight / 3
  CSS.highlights?.set(HIGHLIGHT, new Highlight(range))
  return true
}
