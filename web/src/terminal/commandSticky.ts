import type { Terminal } from '@xterm/xterm'
import { formatCommandDuration } from './commandNotices'
import { commandAtTop, onCommandFinished, onCommandStarted, type ReadCommand } from './commandOutput'

interface StickyStatus {
  mark: string
  label: string
  className: string
}

const statusOf = (read: ReadCommand): StickyStatus => {
  if (read.running) {
    return { mark: '●', label: 'en cours', className: 'is-running' }
  }
  if (!read.finished) {
    return { mark: '·', label: 'terminée', className: '' }
  }
  const duration = formatCommandDuration(read.finished.durationMs)
  return read.finished.success ? { mark: '✓', label: duration, className: 'is-success' } : { mark: '✗', label: `en échec après ${duration}`, className: 'is-failure' }
}

const control = (tag: 'button' | 'span', className: string, tip?: string, run?: () => void): HTMLElement => {
  const element = document.createElement(tag)
  element.className = className
  if (element instanceof HTMLButtonElement) {
    element.type = 'button'
  }
  if (tip) {
    element.dataset.tip = tip
  }
  if (run) {
    element.addEventListener('click', (event) => {
      event.stopPropagation()
      run()
    })
  }
  return element
}

export const trackStickyCommand = (terminal: Terminal): void => {
  let read: ReadCommand | null = null
  let frame = 0
  const sticky = control('span', 'tily-command-sticky')
  sticky.dataset.commandSticky = ''
  sticky.style.display = 'none'
  sticky.addEventListener('mousedown', (event) => event.stopPropagation())
  const mark = control('span', 'tily-sticky-mark')
  const command = control('button', 'tily-sticky-command', 'Remonter au début de cette commande', () => read && terminal.scrollToLine(read.row))
  const outcome = control('span', 'tily-sticky-outcome')
  const previous = control('button', 'tily-sticky-step', 'Commande précédente', () => (read?.previous == null ? terminal.scrollToTop() : terminal.scrollToLine(read.previous)))
  const next = control('button', 'tily-sticky-step', 'Commande suivante', () => (read?.next == null ? terminal.scrollToBottom() : terminal.scrollToLine(read.next)))
  previous.textContent = '↑'
  next.textContent = '↓'
  sticky.append(mark, command, outcome, previous, next)

  const update = () => {
    frame = 0
    const host = terminal.element
    if (!host) {
      return
    }
    if (sticky.parentElement !== host) {
      host.append(sticky)
    }
    const buffer = terminal.buffer.active
    read = buffer.viewportY < buffer.baseY ? commandAtTop(terminal) : null
    sticky.style.display = read ? '' : 'none'
    if (!read) {
      return
    }
    const status = statusOf(read)
    sticky.className = `tily-command-sticky ${status.className}`
    mark.textContent = status.mark
    command.textContent = read.command || 'commande'
    outcome.textContent = status.label
  }
  const schedule = () => {
    if (frame === 0) {
      frame = requestAnimationFrame(update)
    }
  }
  terminal.onScroll(schedule)
  terminal.onResize(schedule)
  onCommandStarted(terminal, schedule)
  onCommandFinished(terminal, schedule)
}
