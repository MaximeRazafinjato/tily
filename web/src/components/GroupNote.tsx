import { useState, type ChangeEvent, type KeyboardEvent } from 'react'
import { SyncReleaseKind } from '../bridge/syncMessages'
import { setGroupNote } from '../groups/workspaceGroupActions'
import { NOTE_MAX_CHARS } from '../model/session'
import { findGroup } from '../model/workspaceGroups'
import { changeNote, handleNoteKeys, leaveNote, type NoteEditor } from '../notes/noteEditing'
import { useSessionStore } from '../store/sessionStore'
import { useSyncStore } from '../store/syncStore'
import { useUiStore } from '../store/uiStore'
import { noteQuarantined, SyncNoteKind } from '../sync/syncQuarantine'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { NOTE_SUBTITLE, NOTE_TEXTAREA } from './noteStyles'
import { SyncReceivedBanner } from './SyncReceivedBanner'

interface GroupNoteProps {
  groupId: string
}

export function GroupNote({ groupId }: GroupNoteProps) {
  const group = useSessionStore((state) => (state.session ? findGroup(state.session, groupId) : undefined))
  const requested = useUiStore((state) => state.groupNoteRequest === groupId)
  const received = useSyncStore((state) => noteQuarantined(SyncNoteKind.Group, groupId, state.quarantine))
  const note = group?.note ?? ''
  const [open, setOpen] = useState(() => note !== '' || requested)
  if (requested && !open) {
    setOpen(true)
  }
  if (!group) {
    return null
  }
  const editor: NoteEditor = { ownerId: groupId, note, readOnly: false, received, releaseKind: SyncReleaseKind.GroupNote, save: setGroupNote }
  const label = `Notes du groupe ${group.name}`

  const handleToggle = () => setOpen(!open)
  const handleChange = (event: ChangeEvent<HTMLTextAreaElement>) => changeNote(editor, event)
  const handleBlur = () => leaveNote(editor)
  const handleKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => handleNoteKeys(editor, event)

  return (
    <div className={`flex shrink-0 flex-col gap-[6px] ${open ? 'h-[35%] min-h-[96px]' : ''}`}>
      <button type="button" aria-expanded={open} data-tip={group.name} className="flex h-[22px] min-w-0 cursor-pointer items-center gap-[6px] self-start rounded-md pr-[6px] text-tily-muted hover:text-tily-ink" onClick={handleToggle}>
        <Icon name={IconName.Chevron} size={9} className={`shrink-0 transition-transform duration-[120ms] ease-out ${open ? 'rotate-90' : ''}`} />
        <span className={NOTE_SUBTITLE}>Notes du groupe</span>
        {!open && note && <Icon name={IconName.Note} size={11} />}
      </button>
      {open && received && <SyncReceivedBanner />}
      {open && (
        <textarea
          data-group-note=""
          value={note}
          maxLength={NOTE_MAX_CHARS}
          spellCheck={false}
          placeholder="Notes du groupe…"
          aria-label={label}
          className={`${NOTE_TEXTAREA} flex-1`}
          onChange={handleChange}
          onKeyDown={handleKeyDown}
          onBlur={handleBlur}
        />
      )}
    </div>
  )
}
