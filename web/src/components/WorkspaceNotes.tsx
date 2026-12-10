import type { ChangeEvent, KeyboardEvent } from 'react'
import { useShallow } from 'zustand/react/shallow'
import { SyncReleaseKind } from '../bridge/syncMessages'
import { activeWorkspace, NOTE_MAX_CHARS } from '../model/session'
import { changeNote, handleNoteKeys, leaveNote, type NoteEditor } from '../notes/noteEditing'
import { useSessionStore } from '../store/sessionStore'
import { useSyncStore } from '../store/syncStore'
import { noteQuarantined, SyncNoteKind } from '../sync/syncQuarantine'
import { GroupNote } from './GroupNote'
import { InfoTip } from './InfoTip'
import { LinkedNoteBanner } from './LinkedNoteBanner'
import { SyncReceivedBanner } from './SyncReceivedBanner'
import { NOTE_HELP, NOTE_SUBTITLE, NOTE_TEXTAREA } from './noteStyles'

const NOTE_HINT_ID = 'workspace-note-hint'

const saveWorkspaceNote = (workspaceId: string, note: string): void => useSessionStore.getState().setWorkspaceNote(workspaceId, note)

export function WorkspaceNotes() {
  const { id, name, note, linked, group } = useSessionStore(
    useShallow((state) => {
      const workspace = state.session ? activeWorkspace(state.session) : undefined
      return { id: workspace?.id, name: workspace?.name ?? '', note: workspace?.note ?? '', linked: workspace?.linkedNote === true, group: workspace?.group }
    }),
  )
  const received = useSyncStore((state) => id !== undefined && noteQuarantined(SyncNoteKind.Workspace, id, state.quarantine))
  const editor: NoteEditor = { ownerId: id, note, readOnly: linked, received, releaseKind: SyncReleaseKind.WorkspaceNote, save: saveWorkspaceNote }

  const handleChange = (event: ChangeEvent<HTMLTextAreaElement>) => changeNote(editor, event)
  const handleBlur = () => leaveNote(editor)
  const handleKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => handleNoteKeys(editor, event)

  return (
    <section aria-label="Notes du workspace" className="relative flex min-h-0 flex-1 flex-col gap-[8px] px-[12px] pt-[4px] pb-[12px]">
      {group && <GroupNote key={group} groupId={group} />}
      {group && <h3 className={`flex h-[22px] shrink-0 items-center text-tily-muted ${NOTE_SUBTITLE}`}>Notes du workspace</h3>}
      {linked && id && <LinkedNoteBanner workspaceId={id} workspaceName={name} />}
      {received && <SyncReceivedBanner />}
      <div className="relative flex min-h-0 flex-1 flex-col">
        <textarea
          readOnly={linked}
          data-workspace-note=""
          value={note}
          maxLength={NOTE_MAX_CHARS}
          spellCheck={false}
          placeholder="Notes du workspace…"
          aria-label="Notes du workspace"
          className={`${NOTE_TEXTAREA} flex-1`}
          onChange={handleChange}
          onKeyDown={handleKeyDown}
          onBlur={handleBlur}
          aria-describedby={NOTE_HINT_ID}
        />
        <span className="absolute top-[8px] right-[8px] flex">
          <InfoTip text={NOTE_HELP} />
        </span>
      </div>
      <p id={NOTE_HINT_ID} className="sr-only">
        {NOTE_HELP}
      </p>
    </section>
  )
}
