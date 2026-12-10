import type { ChangeEvent, KeyboardEvent } from 'react'
import type { SyncReleaseKind } from '../bridge/syncMessages'
import { focusActivePane } from '../explorer/fileExplorerActions'
import { releaseSyncQuarantine } from '../sync/syncActions'
import { sendTextToActivePane } from '../terminal/terminalActions'
import { closeNoteTyping, NoteHistoryCommand, noteHistoryCommandOf, recordNoteEdit, redoNoteEdit, undoNoteEdit } from './noteHistory'

const LINE_BREAK = '\n'
const TRAILING_LINE_BREAKS = /[\r\n]+$/

export interface NoteEditor {
  ownerId: string | undefined
  note: string
  readOnly: boolean
  received: boolean
  releaseKind: SyncReleaseKind
  save: (ownerId: string, note: string) => void
}

const releaseReceivedNote = ({ received, releaseKind }: NoteEditor, ownerId: string): void => {
  if (received) {
    releaseSyncQuarantine(releaseKind, ownerId)
  }
}

const noteTextToSend = (value: string, start: number, end: number): string => {
  if (start !== end) {
    return value.slice(start, end).replace(TRAILING_LINE_BREAKS, '')
  }
  const lineStart = value.lastIndexOf(LINE_BREAK, start - 1) + 1
  const lineEnd = value.indexOf(LINE_BREAK, start)
  return value.slice(lineStart, lineEnd < 0 ? value.length : lineEnd)
}

const revealSelection = (textarea: HTMLTextAreaElement): void => {
  textarea.blur()
  textarea.focus()
}

const applyNoteHistory = (textarea: HTMLTextAreaElement, editor: NoteEditor, command: NoteHistoryCommand): void => {
  const { ownerId, save } = editor
  if (!ownerId) {
    return
  }
  const restore = command === NoteHistoryCommand.Undo ? undoNoteEdit(ownerId, textarea.value) : redoNoteEdit(ownerId, textarea.value)
  if (restore) {
    textarea.value = restore.value
    textarea.setSelectionRange(restore.selectionStart, restore.selectionEnd)
    revealSelection(textarea)
    releaseReceivedNote(editor, ownerId)
    save(ownerId, restore.value)
  }
}

export const changeNote = (editor: NoteEditor, event: ChangeEvent<HTMLTextAreaElement>): void => {
  if (editor.ownerId) {
    const { value, selectionEnd } = event.target
    const inputType = event.nativeEvent instanceof InputEvent ? event.nativeEvent.inputType : ''
    recordNoteEdit(editor.ownerId, editor.note, value, selectionEnd, inputType)
    releaseReceivedNote(editor, editor.ownerId)
    editor.save(editor.ownerId, value)
  }
}

export const leaveNote = ({ ownerId }: NoteEditor): void => {
  if (ownerId) {
    closeNoteTyping(ownerId)
  }
}

export const handleNoteKeys = (editor: NoteEditor, event: KeyboardEvent<HTMLTextAreaElement>): void => {
  const historyCommand = event.nativeEvent.isComposing ? undefined : noteHistoryCommandOf(event)
  if (historyCommand) {
    event.preventDefault()
    if (!editor.readOnly) {
      applyNoteHistory(event.currentTarget, editor, historyCommand)
    }
  } else if (event.key === 'Escape') {
    event.preventDefault()
    focusActivePane()
  } else if (event.key === 'Enter' && event.ctrlKey && !event.altKey) {
    event.preventDefault()
    const { value, selectionStart, selectionEnd } = event.currentTarget
    sendTextToActivePane(noteTextToSend(value, selectionStart, selectionEnd), event.shiftKey, editor.received)
  }
}
