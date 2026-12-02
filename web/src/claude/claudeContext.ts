export enum PieceKind {
  Selection = 'selection',
  CommandOutput = 'commandOutput',
  File = 'file',
  DiffLines = 'diffLines',
  Review = 'review',
  Commit = 'commit',
  FileExtract = 'fileExtract',
  BrowserErrors = 'browserErrors',
  TerminalLine = 'terminalLine',
  Element = 'element',
  Capture = 'capture',
  CiJob = 'ciJob',
  Discussion = 'discussion',
  SearchResults = 'searchResults',
}

export interface ReviewDelivery {
  root: string
  ids: string[]
  tree: string
}

export interface ContextPiece {
  id: string
  kind: PieceKind
  label: string
  heading: string
  body: string
  review?: ReviewDelivery
}

export enum KeptLines {
  First = 'first',
  Last = 'last',
}

const MAX_LINES = 300
const LINE_BREAK = /\r?\n/
const CARRIAGE_RETURN = /\r\n?/g
const BACKTICK_RUN = /`+/g
const MIN_FENCE = 3
const BLOCK_SEPARATOR = '\n\n'

const linesLabel = (count: number): string => (count === 1 ? '1 ligne' : `${count} lignes`)

export const lineCount = (text: string): number => text.split(LINE_BREAK).length

const TAB = 0x09
const LINE_FEED = 0x0a
const INVISIBLE_RANGES: [number, number][] = [
  [0x00, 0x1f],
  [0x7f, 0x9f],
  [0x200b, 0x200f],
  [0x2028, 0x202e],
  [0x2060, 0x2064],
  [0xfeff, 0xfeff],
]

const isInvisible = (character: string): boolean => {
  const code = character.codePointAt(0) ?? 0
  return code !== TAB && code !== LINE_FEED && INVISIBLE_RANGES.some(([low, high]) => code >= low && code <= high)
}

export const visibleText = (text: string): string =>
  Array.from(text.replace(CARRIAGE_RETURN, '\n'))
    .filter((character) => !isInvisible(character))
    .join('')

export const boundedExtract = (text: string, kept: KeptLines): string => {
  const lines = visibleText(text).replace(/\s+$/, '').split(LINE_BREAK)
  if (lines.length <= MAX_LINES) {
    return lines.join('\n')
  }
  const cut = `… ${linesLabel(lines.length - MAX_LINES)} coupées …`
  return kept === KeptLines.Last ? [cut, ...lines.slice(-MAX_LINES)].join('\n') : [...lines.slice(0, MAX_LINES), cut].join('\n')
}

const fenceFor = (body: string): string => {
  const longest = Math.max(0, ...(body.match(BACKTICK_RUN) ?? []).map((run) => run.length))
  return '`'.repeat(Math.max(MIN_FENCE, longest + 1))
}

const blockOf = (piece: ContextPiece): string => {
  if (piece.kind === PieceKind.Review) {
    return piece.body
  }
  if (piece.body.length === 0) {
    return piece.heading
  }
  const fence = fenceFor(piece.body)
  return `${piece.heading}\n${fence}\n${piece.body}\n${fence}`
}

export const composeForClaude = (pieces: ContextPiece[], message: string): string => {
  const trimmed = visibleText(message).trim()
  return [...pieces.map(blockOf), ...(trimmed.length > 0 ? [trimmed] : [])].join(BLOCK_SEPARATOR)
}

export const selectionPiece = (id: string, text: string, place: string): ContextPiece => {
  const body = boundedExtract(text, KeptLines.First)
  return {
    id,
    kind: PieceKind.Selection,
    label: `Sélection · ${linesLabel(lineCount(text))}`,
    heading: `Sélection du terminal ${place} :`,
    body,
  }
}

export const commandOutputPiece = (id: string, command: string, output: string, success: boolean, place: string): ContextPiece => {
  const name = command.trim().split(LINE_BREAK)[0] || 'commande'
  const outcome = success ? '' : ' (en échec)'
  return {
    id,
    kind: PieceKind.CommandOutput,
    label: `Sortie de « ${name} » · ${linesLabel(lineCount(output))}`,
    heading: `Sortie de « ${name} »${outcome}, terminal ${place} :`,
    body: boundedExtract(output, KeptLines.Last),
  }
}

export const fileExtractPiece = (id: string, path: string, name: string, text: string): ContextPiece => ({
  id,
  kind: PieceKind.FileExtract,
  label: `Extrait de ${name} · ${linesLabel(lineCount(text))}`,
  heading: `Extrait de ${path} :`,
  body: boundedExtract(text, KeptLines.First),
})

export const searchResultsPiece = (id: string, pattern: string, root: string, lines: string[], total: number): ContextPiece => ({
  id,
  kind: PieceKind.SearchResults,
  label: `Recherche « ${pattern} » · ${total} résultat${total > 1 ? 's' : ''}`,
  heading: `Résultats de la recherche « ${pattern} » dans ${root} (fichier:ligne: texte) :`,
  body: boundedExtract(lines.join(String.fromCharCode(10)), KeptLines.First),
})

export const terminalLinePiece = (id: string, location: string, text: string): ContextPiece => ({
  id,
  kind: PieceKind.TerminalLine,
  label: `Ligne trouvée · ${location}`,
  heading: `Ligne trouvée dans le terminal ${location}, avec son contexte :`,
  body: boundedExtract(text, KeptLines.First),
})

export const commitPiece = (id: string, sha: string, subject: string, author: string, root: string): ContextPiece => ({
  id,
  kind: PieceKind.Commit,
  label: `Commit ${sha.slice(0, 8)} · ${subject}`,
  heading: `Commit ${sha} de ${author} dans le dépôt ${root} : « ${subject} » (git show ${sha.slice(0, 12)} pour ses modifications)`,
  body: '',
})

export const filePiece = (id: string, path: string, name: string): ContextPiece => ({
  id,
  kind: PieceKind.File,
  label: name,
  heading: `Fichier : ${path}`,
  body: '',
})
