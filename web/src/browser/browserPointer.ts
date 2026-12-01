import { create } from 'zustand'
import { bridge } from '../bridge/bridge'
import type { PointedElement } from '../bridge/browserMessages'
import { boundedExtract, KeptLines, PieceKind } from '../claude/claudeContext'
import { sendExtractToClaudeFrom } from '../claude/claudeSendActions'
import { useHostStore } from '../store/hostStore'
import { useBrowserStore } from '../store/browserStore'

interface PointerState {
  pane: string | null
  setPane: (pane: string | null) => void
}

export const usePointerStore = create<PointerState>()((set) => ({
  pane: null,
  setPane: (pane) => set({ pane }),
}))

const POINTING = 'Cliquez l’élément de la page à montrer à Claude.'
const CANCELED = 'Pointage annulé.'

export const togglePointing = (paneId: string): void => {
  const { pane, setPane } = usePointerStore.getState()
  const starting = pane !== paneId
  if (pane && pane !== paneId) {
    bridge.send({ type: 'browser.point', pane, visible: false })
  }
  bridge.send({ type: 'browser.point', pane: paneId, visible: starting })
  setPane(starting ? paneId : null)
  if (starting) {
    useHostStore.getState().setStatus(POINTING)
  }
}

export const receivePointed = (paneId: string, element: PointedElement | null): void => {
  usePointerStore.getState().setPane(null)
  if (!element) {
    useHostStore.getState().setStatus(CANCELED)
    return
  }
  const url = useBrowserStore.getState().states[paneId]?.url ?? ''
  const name = element.component ? `<${element.component}>` : `<${element.tag}>`
  const lines = [element.text ? `Texte : ${element.text}` : '', `HTML : ${element.html}`].filter(Boolean)
  sendExtractToClaudeFrom(paneId, {
    kind: PieceKind.Element,
    label: `Élément ${name}`,
    heading: `Élément pointé sur la page ${url} : ${element.selector}${element.component ? `, composant <${element.component}>` : ''}, ${element.width}×${element.height} px :`,
    body: boundedExtract(lines.join('\n'), KeptLines.First),
  })
}
