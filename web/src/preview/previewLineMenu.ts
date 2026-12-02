import type { ActionMenuItem } from '../components/ActionMenu'
import { openLineInEditor, sendLineToClaude, showLineHistory } from './lineHistoryActions'

const NEWLINE = '\n'

export interface PreviewLineMenu {
  x: number
  y: number
  line: number
  text: string
}

export const lineAtPoint = (body: HTMLElement, x: number, y: number): { line: number; text: string } | null => {
  const text = body.querySelector<HTMLElement>('pre')
  const caret = document.caretRangeFromPoint(x, y)
  if (!text || !caret || !text.contains(caret.startContainer)) {
    return null
  }
  const before = document.createRange()
  before.setStart(text, 0)
  before.setEnd(caret.startContainer, caret.startOffset)
  const line = before.toString().split(NEWLINE).length
  return { line, text: (text.textContent ?? '').split(NEWLINE)[line - 1] ?? '' }
}

export const previewLineItems = (path: string, menu: PreviewLineMenu): ActionMenuItem[] => [
  { id: 'line-history', label: `Historique de la ligne ${menu.line}`, run: () => showLineHistory(path, menu.line) },
  { id: 'line-claude', label: `Envoyer la ligne ${menu.line} à Claude`, run: () => sendLineToClaude(path, menu.line, menu.text) },
  { id: 'line-editor', label: `Ouvrir dans l’éditeur à la ligne ${menu.line}`, run: () => openLineInEditor(path, menu.line) },
]
