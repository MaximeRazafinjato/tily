import { BrowserLogLevel, type BrowserConsoleEntry, type BrowserEntries, type BrowserNetworkEntry } from '../bridge/browserMessages'
import { boundedExtract, KeptLines, PieceKind } from '../claude/claudeContext'
import { sendExtractToClaude } from '../claude/claudeSendActions'
import { requestBrowser } from './browserRequests'

const CONSOLE_LIMIT = 50
const NETWORK_LIMIT = 30

export interface BrowserErrorReport {
  console: BrowserConsoleEntry[]
  network: BrowserNetworkEntry[]
}

export const consoleLine = (entry: BrowserConsoleEntry): string =>
  `${entry.text}${entry.url ? ` (${entry.url}${entry.line ? `:${entry.line}` : ''})` : ''}`

export const networkLine = (entry: BrowserNetworkEntry): string =>
  `${entry.method} ${entry.url} → ${entry.status ? `${entry.status}${entry.statusText ? ` ${entry.statusText}` : ''}` : (entry.error ?? 'échec')}`

export const errorCount = (report: BrowserErrorReport): number => report.console.length + report.network.length

export const loadBrowserErrors = async (paneId: string): Promise<BrowserErrorReport> => {
  const [console, network] = await Promise.all([
    requestBrowser<BrowserEntries<BrowserConsoleEntry>>({ type: 'browser.console', pane: paneId, level: BrowserLogLevel.Error, sinceLoad: true, limit: CONSOLE_LIMIT }),
    requestBrowser<BrowserEntries<BrowserNetworkEntry>>({ type: 'browser.network', pane: paneId, failedOnly: true, sinceLoad: true, limit: NETWORK_LIMIT }),
  ])
  return { console: console.entries, network: network.entries }
}

export const sendBrowserErrorsToClaude = (url: string, report: BrowserErrorReport): void => {
  const lines = [...report.console.map((entry) => `Console : ${consoleLine(entry)}`), ...report.network.map((entry) => `Réseau : ${networkLine(entry)}`)]
  sendExtractToClaude({
    kind: PieceKind.BrowserErrors,
    label: `Erreurs de la page · ${errorCount(report)}`,
    heading: `Erreurs de la page ${url} depuis son dernier chargement :`,
    body: boundedExtract(lines.join('\n'), KeptLines.Last),
  })
}
