import type { IClipboardProvider } from '@xterm/addon-clipboard'
import { StatusLevel, useHostStore } from '../store/hostStore'

const MAX_COPIED_CHARS = 1_000_000
const REFUSED_READ = ''
const COPIED_BY_PROGRAM = 'Un programme du terminal a copié du texte dans le presse-papiers.'
const COPY_TOO_LARGE = 'Copie refusée : un programme du terminal a envoyé plus d’un million de caractères au presse-papiers.'
const COPY_FAILED = 'Un programme du terminal n’a pas pu copier dans le presse-papiers.'

const reportStatus = (message: string, level: StatusLevel) => (): void => useHostStore.getState().setStatus(message, level)

const writeFromProgram = (_selection: string, text: string): void => {
  if (text.length > MAX_COPIED_CHARS) {
    reportStatus(COPY_TOO_LARGE, StatusLevel.Warning)()
    return
  }

  void navigator.clipboard.writeText(text).then(reportStatus(COPIED_BY_PROGRAM, StatusLevel.Info), reportStatus(COPY_FAILED, StatusLevel.Error))
}

export const terminalClipboard: IClipboardProvider = {
  readText: () => REFUSED_READ,
  writeText: writeFromProgram,
}
