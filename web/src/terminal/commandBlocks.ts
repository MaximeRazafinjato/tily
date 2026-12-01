import type { IDecoration, Terminal } from '@xterm/xterm'
import { sendFinishedCommandToClaude } from '../claude/claudeSendActions'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { formatCommandDuration } from './commandNotices'
import { commandRow, commandTracking, finishedCommandOutput, onCommandFinished, onCommandStarted, type FinishedCommand } from './commandOutput'

const BLOCK_CLASS = 'tily-command-block'
const ENTER = String.fromCharCode(13)
const NORMAL_BUFFER = 'normal'
const NO_OUTPUT = 'Cette commande n’a pas de sortie à reprendre.'
const STILL_RUNNING = 'Une commande tourne encore dans ce terminal.'

interface BlockAction {
  label: string
  tip: string
  run: () => void
}

const copy = (text: string, done: string): void => {
  navigator.clipboard.writeText(text).then(
    () => useHostStore.getState().setStatus(done),
    () => useHostStore.getState().setStatus('Copie dans le presse-papiers impossible.', StatusLevel.Error),
  )
}

const button = (label: string, tip: string, run: () => void, className: string): HTMLButtonElement => {
  const element = document.createElement('button')
  element.type = 'button'
  element.className = className
  element.textContent = label
  element.dataset.tip = tip
  element.addEventListener('mousedown', (event) => event.stopPropagation())
  element.addEventListener('click', (event) => {
    event.stopPropagation()
    run()
  })
  return element
}

const actionsOf = (terminal: Terminal, paneId: string, command: FinishedCommand): BlockAction[] => [
  { label: 'Copier', tip: `Copier la commande « ${command.command} »`, run: () => copy(command.command, 'Commande copiée.') },
  {
    label: 'Sortie',
    tip: 'Copier la sortie de la commande',
    run: () => {
      const output = finishedCommandOutput(terminal, command.id)
      if ('text' in output) {
        copy(output.text, 'Sortie copiée.')
      } else {
        useHostStore.getState().setStatus(NO_OUTPUT, StatusLevel.Error)
      }
    },
  },
  {
    label: 'Relancer',
    tip: `Relancer « ${command.command} » dans ce terminal`,
    run: () => (commandTracking(terminal).running ? useHostStore.getState().setStatus(STILL_RUNNING, StatusLevel.Error) : terminal.input(command.command + ENTER, false)),
  },
  { label: 'Claude', tip: 'Envoyer la commande et sa sortie à Claude', run: () => sendFinishedCommandToClaude(paneId, command.id) || useHostStore.getState().setStatus(NO_OUTPUT, StatusLevel.Error) },
]

const outcomeTip = (command: FinishedCommand): string =>
  `${command.command} · ${command.success ? 'réussie' : 'en échec'} en ${formatCommandDuration(command.durationMs)} · survoler pour les actions`

const decorateRow = (terminal: Terminal, row: number): IDecoration | undefined => {
  const buffer = terminal.buffer.active
  if (buffer.type !== NORMAL_BUFFER) {
    return undefined
  }
  const marker = terminal.registerMarker(row - (buffer.baseY + buffer.cursorY))
  return marker ? terminal.registerDecoration({ marker, x: 0, width: terminal.cols, layer: 'top' }) : undefined
}

const fullWidth = (element: HTMLElement): void => {
  element.style.left = '0'
  element.style.width = '100%'
}

export const trackCommandBlocks = (terminal: Terminal, paneId: string): void => {
  let lastPill: HTMLElement | null = null
  let running: IDecoration | undefined
  onCommandStarted(terminal, (row, command) => {
    running?.dispose()
    running = decorateRow(terminal, row.line)
    running?.onRender((element) => {
      fullWidth(element)
      if (element.classList.contains(BLOCK_CLASS)) {
        return
      }
      element.classList.add(BLOCK_CLASS, 'is-running')
      const dot = document.createElement('span')
      dot.className = 'tily-block-dot'
      dot.dataset.tip = `${command} · en cours`
      element.append(dot)
    })
  })
  onCommandFinished(terminal, (command) => {
    running?.dispose()
    running = undefined
    lastPill?.remove()
    lastPill = null
    const row = commandRow(terminal, command.id)
    const decoration = row === null ? undefined : decorateRow(terminal, row)
    if (!decoration) {
      return
    }
    const pill = command.success
      ? null
      : button(`✗ En échec après ${formatCommandDuration(command.durationMs)} · Envoyer l’erreur à Claude`, 'Envoyer la commande et sa sortie à Claude', () => sendFinishedCommandToClaude(paneId, command.id), 'tily-block-pill')
    lastPill = pill
    decoration.onRender((element) => {
      fullWidth(element)
      if (element.classList.contains(BLOCK_CLASS)) {
        return
      }
      element.classList.add(BLOCK_CLASS, command.success ? 'is-success' : 'is-failure')
      element.dataset.commandBlock = String(command.id)
      const dot = document.createElement('span')
      dot.className = 'tily-block-dot'
      dot.dataset.tip = outcomeTip(command)
      const actions = document.createElement('span')
      actions.className = 'tily-block-actions'
      actions.append(...actionsOf(terminal, paneId, command).map((action) => button(action.label, action.tip, action.run, 'tily-block-action')))
      element.append(...(pill ? [pill] : []), dot, actions)
    })
  })
}
