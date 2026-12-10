import { useCallback, useEffect, useState, type KeyboardEvent, type MouseEvent, type PointerEvent } from 'react'
import { AttentionKind, PickTarget, type AppearanceSettings, type ImportedPreferences, type NotificationSettings, type PersistenceSettings, type PickedPath, type Settings, type SettingsSnapshot, type ShortcutSettings } from '../bridge/messages'
import { AmbianceSource, type AmbianceSettings } from '../bridge/appearanceMessages'
import { AMBIANCE_MEDIA_FIELD, AMBIANCE_MEDIA_PICK_FIELD } from '../ambiance/ambianceActions'
import type { WorktreeProjectFolder, WorktreeSettings } from '../bridge/worktreeMessages'
import { revealInExplorer } from '../explorer/fileExplorerActions'
import { sameFolder } from '../worktree/worktreePaths'
import { useHostStore } from '../store/hostStore'
import { useSyncStore } from '../store/syncStore'
import { useUiStore } from '../store/uiStore'
import { adminCodeTyped, countsForAdminCode, withTypedKey, type TypedKey } from './adminCode'
import { AchievementsSettingsSection } from './AchievementsSettingsSection'
import { AdminSettingsSection } from './AdminSettingsSection'
import { AmbianceSettingsSection } from './AmbianceSettingsSection'
import { AppearanceSettingsSection } from './AppearanceSettingsSection'
import { AgentSettingsSection } from './AgentSettingsSection'
import { Icon } from './Icon'
import { IconName } from './iconName'
import { keepTabInside } from './focusTrap'
import { NotificationSettingsSection } from './NotificationSettingsSection'
import { NUMBER_FIELDS, numberFieldId, numberTextOf, valueWithin, type NumberField, type NumberTexts } from './persistenceFields'
import { ProjectSettingsSection } from './ProjectSettingsSection'
import { ReleaseNotesSettingsSection } from './ReleaseNotesSettingsSection'
import { SettingsNav } from './SettingsNav'
import { PUBLIC_SETTINGS_SECTIONS, SETTINGS_SECTION_LABELS, SettingsSection, settingsTabId } from './settingsSections'
import { SETTINGS_HINT, SETTINGS_ICON_BUTTON, SETTINGS_PRIMARY, SETTINGS_SECONDARY } from './settingsStyles'
import { ShellSettingsSection } from './ShellSettingsSection'
import { ShortcutSettingsSection } from './ShortcutSettingsSection'
import { SyncSettingsSection } from './SyncSettingsSection'
import { TerminalSettingsSection } from './TerminalSettingsSection'
import { UpdateSettingsSection } from './UpdateSettingsSection'

interface SettingsDialogProps {
  snapshot: SettingsSnapshot | null
  pickedPath: PickedPath | null
  imported: ImportedPreferences | null
  onClose: () => void
  onSave: (settings: Settings) => void
  onPick: (field: string, target: PickTarget) => void
  onExport: () => void
  onImport: () => void
  onInstallHooks: () => void
  onRemoveHooks: () => void
  onTestNotification: (notifications: NotificationSettings, kind: AttentionKind) => void
}

interface FocusRequest {
  field: keyof PersistenceSettings
}

const SHELL_FIELD_PREFIX = 'shell:'
const EDITOR_FIELD = 'editor'
const PROJECTS_ROOT_FIELD = 'projectsRoot'
const ADDITIONAL_PROJECTS_ROOT_FIELD = 'additionalProjectsRoot'
const WORKTREE_FOLDER_FIELD = 'worktreeFolder'
const SOUND_FIELD = 'notificationSound'
const DONE_SOUND_FIELD = 'notificationDoneSound'
const PANEL_ID = 'settings-panel'
const IMPORT = 'Importer des préférences JSON'
const EXPORT = 'Exporter la configuration enregistrée'
const REVEAL_FILES = 'Ouvrir le dossier des réglages'
const NOTICE = 'rounded border bg-tily-paper px-3 py-2 text-[12px]'
const ADMIN_SECTIONS = Object.values(SettingsSection)
const SYNC_FIELD = '[data-sync-field]'
const RECEIVED_WHILE_EDITING = 'Une configuration reçue a changé les réglages enregistrés : Enregistrer la remplace par vos modifications, Annuler les abandonne.'

const comparable = (settings: Settings): Settings => ({ ...settings, shells: Object.fromEntries(Object.entries(settings.shells).filter(([, path]) => path.trim().length > 0)) })

const differs = (draft: Settings, settings: Settings): boolean => JSON.stringify(comparable(draft)) !== JSON.stringify(comparable(settings))

const fromSyncField = (target: EventTarget): boolean => target instanceof Element && target.closest(SYNC_FIELD) !== null

export function SettingsDialog({ snapshot, pickedPath, imported, onClose, onSave, onPick, onExport, onImport, onInstallHooks, onRemoveHooks, onTestNotification }: SettingsDialogProps) {
  const version = useHostStore((state) => state.version)
  const [draft, setDraft] = useState<Settings | null>(null)
  const [seenSnapshot, setSeenSnapshot] = useState<SettingsSnapshot | null>(null)
  const [seenPick, setSeenPick] = useState<PickedPath | null>(pickedPath)
  const [seenImport, setSeenImport] = useState<ImportedPreferences | null>(imported)
  const [importSource, setImportSource] = useState<string | null>(null)
  const [importWarnings, setImportWarnings] = useState<string[]>([])
  const [numberTexts, setNumberTexts] = useState<NumberTexts>({})
  const [closeHeld, setCloseHeld] = useState(false)
  const [openedSection] = useState(() => useUiStore.getState().settingsSection)
  const [section, setSection] = useState(openedSection)
  const [focusRequest, setFocusRequest] = useState<FocusRequest | null>(null)
  const [adminUnlocked, setAdminUnlocked] = useState(false)
  const appliedAt = useSyncStore((state) => state.appliedAt)
  const [seenAppliedAt, setSeenAppliedAt] = useState(appliedAt)
  const [receivedWhileEditing, setReceivedWhileEditing] = useState(false)
  const [settingsMovedWhileEditing, setSettingsMovedWhileEditing] = useState(false)
  let settingsMoved = settingsMovedWhileEditing
  if (snapshot !== seenSnapshot) {
    const edited = Boolean(draft && seenSnapshot && (importSource !== null || differs(draft, seenSnapshot.settings)))
    setSeenSnapshot(snapshot)
    if (!snapshot || !edited) {
      setDraft(snapshot ? structuredClone(snapshot.settings) : null)
      setImportSource(null)
      setImportWarnings([])
      setNumberTexts({})
      setReceivedWhileEditing(false)
      settingsMoved = false
    } else if (seenSnapshot && differs(seenSnapshot.settings, snapshot.settings)) {
      settingsMoved = true
    }
    setSettingsMovedWhileEditing(settingsMoved)
  }
  if (imported !== seenImport) {
    setSeenImport(imported)
    if (imported && snapshot) {
      setDraft(structuredClone(imported.settings))
      setImportSource(imported.path)
      setImportWarnings(imported.warnings)
      setNumberTexts({})
    }
  }

  useEffect(() => {
    const handleDocumentKeyDown = (event: globalThis.KeyboardEvent) => {
      if (event.key === 'Escape' && !event.defaultPrevented) {
        event.preventDefault()
        onClose()
      }
    }
    document.addEventListener('keydown', handleDocumentKeyDown)
    return () => document.removeEventListener('keydown', handleDocumentKeyDown)
  }, [onClose])

  useEffect(() => {
    let typed: TypedKey[] = []
    const handleAdminCodeKeyDown = (event: globalThis.KeyboardEvent) => {
      if (!countsForAdminCode(event)) {
        return
      }
      typed = withTypedKey(typed, event.key, event.timeStamp)
      if (adminCodeTyped(typed)) {
        typed = []
        setAdminUnlocked(true)
        setSection(SettingsSection.Admin)
      }
    }
    document.addEventListener('keydown', handleAdminCodeKeyDown)
    return () => document.removeEventListener('keydown', handleAdminCodeKeyDown)
  }, [])

  useEffect(() => {
    if (adminUnlocked) {
      document.getElementById(settingsTabId(SettingsSection.Admin))?.focus()
    }
  }, [adminUnlocked])

  const loaded = draft !== null
  useEffect(() => {
    if (loaded) {
      document.getElementById(settingsTabId(openedSection))?.focus()
    }
  }, [loaded, openedSection])

  useEffect(() => {
    if (focusRequest) {
      document.getElementById(numberFieldId(focusRequest.field))?.focus()
    }
  }, [focusRequest])

  const unsaved = Boolean(draft && snapshot && (importSource !== null || differs(draft, snapshot.settings)))
  if (closeHeld && !unsaved) {
    setCloseHeld(false)
  }
  if (appliedAt !== seenAppliedAt) {
    setSeenAppliedAt(appliedAt)
    setReceivedWhileEditing(receivedWhileEditing || (unsaved && settingsMoved))
    setSettingsMovedWhileEditing(false)
  }
  if (receivedWhileEditing && !unsaved) {
    setReceivedWhileEditing(false)
  }
  const handleBackdropMouseDown = (event: MouseEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget && unsaved) {
      event.preventDefault()
    }
  }
  const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.target !== event.currentTarget) {
      return
    }
    if (unsaved) {
      setCloseHeld(true)
    } else {
      onClose()
    }
  }
  const numberText = (field: NumberField): string => (draft ? numberTextOf(draft, numberTexts, field) : '')
  const invalidNumber = draft ? NUMBER_FIELDS.find((field) => valueWithin(numberText(field), field) === null) : undefined
  const handleSave = () => {
    if (invalidNumber) {
      setSection(SettingsSection.Terminals)
      setFocusRequest({ field: invalidNumber.key })
    } else if (draft) {
      onSave(draft)
    }
  }
  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === 'Enter' && event.ctrlKey) {
      if (fromSyncField(event.target)) {
        return
      }
      event.preventDefault()
      handleSave()
    } else {
      keepTabInside(event)
    }
  }
  const updateDraft = (patch: Partial<Settings>) => setDraft((current) => (current ? { ...current, ...patch } : current))
  const updateWorktrees = (patch: Partial<WorktreeSettings>) => setDraft((current) => (current ? { ...current, worktrees: { ...current.worktrees, ...patch } } : current))
  const updateNotifications = (patch: Partial<NotificationSettings>) => setDraft((current) => (current ? { ...current, notifications: { ...current.notifications, ...patch } } : current))
  if (pickedPath !== seenPick) {
    setSeenPick(pickedPath)
    if (pickedPath && draft) {
      if (pickedPath.field === EDITOR_FIELD) {
        updateDraft({ editor: pickedPath.path })
      } else if (pickedPath.field === PROJECTS_ROOT_FIELD) {
        updateDraft({ projectsRoot: pickedPath.path })
      } else if (pickedPath.field === ADDITIONAL_PROJECTS_ROOT_FIELD) {
        updateDraft({ additionalProjectsRoots: [...draft.additionalProjectsRoots.filter((root) => !sameFolder(root, pickedPath.path)), pickedPath.path] })
      } else if (pickedPath.field === WORKTREE_FOLDER_FIELD) {
        updateWorktrees({ folder: pickedPath.path })
      } else if (pickedPath.field === SOUND_FIELD) {
        updateDraft({ notifications: { ...draft.notifications, sound: pickedPath.path } })
      } else if (pickedPath.field === DONE_SOUND_FIELD) {
        updateDraft({ notifications: { ...draft.notifications, doneSound: pickedPath.path } })
      } else if (pickedPath.field === AMBIANCE_MEDIA_FIELD) {
        const { ambiance } = draft.appearance
        updateDraft({ appearance: { ...draft.appearance, ambiance: { ...ambiance, background: { ...ambiance.background, source: AmbianceSource.Media, mediaPath: pickedPath.path } } } })
      } else if (pickedPath.field.startsWith(SHELL_FIELD_PREFIX)) {
        updateDraft({ shells: { ...draft.shells, [pickedPath.field.slice(SHELL_FIELD_PREFIX.length)]: pickedPath.path } })
      }
    }
  }
  const handlePickShell = (id: string) => onPick(`${SHELL_FIELD_PREFIX}${id}`, PickTarget.File)
  const handlePickEditor = () => onPick(EDITOR_FIELD, PickTarget.File)
  const handlePickProjectsRoot = () => onPick(PROJECTS_ROOT_FIELD, PickTarget.Folder)
  const handlePickAdditionalProjectsRoot = () => onPick(ADDITIONAL_PROJECTS_ROOT_FIELD, PickTarget.Folder)
  const handlePickWorktreeFolder = () => onPick(WORKTREE_FOLDER_FIELD, PickTarget.Folder)
  const handlePickSound = () => onPick(SOUND_FIELD, PickTarget.Sound)
  const handlePickDoneSound = () => onPick(DONE_SOUND_FIELD, PickTarget.Sound)
  const handlePickAmbianceMedia = () => onPick(AMBIANCE_MEDIA_PICK_FIELD, PickTarget.Media)
  const handleShellsChange = (shells: Record<string, string>) => updateDraft({ shells })
  const handleEditorChange = (editor: string) => updateDraft({ editor })
  const handleProjectsRootChange = (projectsRoot: string) => updateDraft({ projectsRoot })
  const handleAdditionalProjectsRootsChange = (additionalProjectsRoots: string[]) => updateDraft({ additionalProjectsRoots })
  const handleWorktreeFoldersChange = (worktreeFolders: WorktreeProjectFolder[]) => updateDraft({ worktreeFolders })
  const handleAutoFetchChange = (autoFetch: boolean) => updateDraft({ git: { autoFetch } })
  const handleNumberChange = (field: NumberField, text: string) => {
    setNumberTexts((current) => ({ ...current, [field.key]: text }))
    const value = valueWithin(text, field)
    if (value !== null) {
      setDraft((current) => (current ? { ...current, persistence: { ...current.persistence, [field.key]: value } } : current))
    }
  }
  const testNotification = (kind: AttentionKind) => {
    if (draft) {
      onTestNotification(draft.notifications, kind)
    }
  }
  const handleTestNotification = () => testNotification(AttentionKind.Waiting)
  const handleTestDoneNotification = () => testNotification(AttentionKind.Done)
  const handleAutoCheckChange = (autoCheck: boolean) => updateDraft({ updates: { autoCheck } })
  const handleTransientBuildServersChange = (transientBuildServers: boolean) =>
    setDraft((current) => (current ? { ...current, persistence: { ...current.persistence, transientBuildServers } } : current))
  const updateAppearance = useCallback((patch: Partial<AppearanceSettings>) => setDraft((current) => (current ? { ...current, appearance: { ...current.appearance, ...patch } } : current)), [])
  const handleFontSizeChange = (fontSize: number) => updateAppearance({ fontSize })
  const handleAmbianceChange = (patch: Partial<AmbianceSettings>) => setDraft((current) => (current ? { ...current, appearance: { ...current.appearance, ambiance: { ...current.appearance.ambiance, ...patch } } } : current))
  const handleShortcutsChange = (shortcuts: ShortcutSettings) => updateDraft({ shortcuts })
  const handleRevealFiles = () => {
    if (snapshot) {
      revealInExplorer(snapshot.files.shells)
    }
  }

  const renderSection = (settings: Settings, current: SettingsSnapshot) => {
    const title = SETTINGS_SECTION_LABELS[section]
    switch (section) {
      case SettingsSection.Shells:
        return <ShellSettingsSection title={title} shellSettings={current.shellSettings} shells={settings.shells} editor={settings.editor} onShellsChange={handleShellsChange} onEditorChange={handleEditorChange} onPickShell={handlePickShell} onPickEditor={handlePickEditor} />
      case SettingsSection.Terminals:
        return <TerminalSettingsSection title={title} fontSize={settings.appearance.fontSize} numberText={numberText} transientBuildServers={settings.persistence.transientBuildServers} onFontSizeChange={handleFontSizeChange} onNumberChange={handleNumberChange} onTransientBuildServersChange={handleTransientBuildServersChange} />
      case SettingsSection.Appearance:
        return <AppearanceSettingsSection title={title} appearance={settings.appearance} onChange={updateAppearance} />
      case SettingsSection.Ambiance:
        return <AmbianceSettingsSection title={title} ambiance={settings.appearance.ambiance} shinyEncounters={current.shinyEncounters} onChange={handleAmbianceChange} onPickMedia={handlePickAmbianceMedia} />
      case SettingsSection.Shortcuts:
        return <ShortcutSettingsSection title={title} shortcuts={settings.shortcuts} defaults={current.shortcutDefaults} onChange={handleShortcutsChange} />
      case SettingsSection.Projects:
        return (
          <ProjectSettingsSection
            title={title}
            projectsRoot={settings.projectsRoot}
            additionalProjectsRoots={settings.additionalProjectsRoots}
            worktrees={settings.worktrees}
            worktreeFolders={settings.worktreeFolders}
            autoFetch={settings.git.autoFetch}
            onProjectsRootChange={handleProjectsRootChange}
            onAdditionalProjectsRootsChange={handleAdditionalProjectsRootsChange}
            onWorktreesChange={updateWorktrees}
            onWorktreeFoldersChange={handleWorktreeFoldersChange}
            onAutoFetchChange={handleAutoFetchChange}
            onPickProjectsRoot={handlePickProjectsRoot}
            onPickAdditionalProjectsRoot={handlePickAdditionalProjectsRoot}
            onPickWorktreeFolder={handlePickWorktreeFolder}
          />
        )
      case SettingsSection.Notifications:
        return (
          <NotificationSettingsSection
            title={title}
            notifications={settings.notifications}
            availability={current.notifications}
            onChange={updateNotifications}
            onPickSound={handlePickSound}
            onPickDoneSound={handlePickDoneSound}
            onTestWaiting={handleTestNotification}
            onTestDone={handleTestDoneNotification}
          />
        )
      case SettingsSection.Agents:
        return <AgentSettingsSection title={title} agents={current.agents} mcp={current.mcp} onInstallHooks={onInstallHooks} onRemoveHooks={onRemoveHooks} />
      case SettingsSection.Sync:
        return <SyncSettingsSection title={title} unsaved={unsaved} />
      case SettingsSection.Updates:
        return <UpdateSettingsSection title={title} autoCheck={settings.updates.autoCheck} onAutoCheckChange={handleAutoCheckChange} />
      case SettingsSection.ReleaseNotes:
        return <ReleaseNotesSettingsSection title={title} />
      case SettingsSection.Achievements:
        return <AchievementsSettingsSection title={title} />
      case SettingsSection.Admin:
        return <AdminSettingsSection title={title} />
    }
  }

  const renderBody = (settings: Settings, current: SettingsSnapshot) => (
    <>
      {receivedWhileEditing && <p className={`${NOTICE} border-tily-warning/50 text-tily-warning`}>{RECEIVED_WHILE_EDITING}</p>}
      {importSource && <p className={`${NOTICE} border-tily-green/50 text-tily-green`}>Préférences lues depuis {importSource}. Rien n’est écrit tant que vous n’enregistrez pas ; Enregistrer remplace la configuration actuelle.</p>}
      {importWarnings.length > 0 && (
        <ul className={`${NOTICE} border-tily-warning/50 text-tily-warning`}>
          {importWarnings.map((warning) => (
            <li key={warning}>{warning}</li>
          ))}
        </ul>
      )}
      {current.warnings.length > 0 && (
        <ul className={`${NOTICE} border-tily-warning/50 text-tily-warning`}>
          {current.warnings.map((warning) => (
            <li key={warning}>{warning}</li>
          ))}
        </ul>
      )}
      {renderSection(settings, current)}
    </>
  )

  return (
    <div className="absolute inset-0 z-30 flex items-start justify-center bg-tily-paper/60 pt-[6vh]" onPointerDown={handleBackdropPointerDown} onMouseDown={handleBackdropMouseDown}>
      <div role="dialog" aria-label="Paramètres" className="flex h-[min(86vh,680px)] w-[780px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={handleKeyDown}>
        <div className="flex items-baseline gap-2 border-b border-tily-line px-4 py-3">
          <h2 className="text-[15px] font-semibold text-tily-ink">Paramètres</h2>
          {version && <span className="text-[13px] text-tily-muted">{`· Tily ${version}`}</span>}
        </div>
        <div className="flex min-h-0 flex-1">
          <SettingsNav sections={adminUnlocked ? ADMIN_SECTIONS : PUBLIC_SETTINGS_SECTIONS} section={section} panelId={PANEL_ID} onSelect={setSection} />
          <div key={section} id={PANEL_ID} role="tabpanel" aria-labelledby={settingsTabId(section)} className="flex min-w-0 flex-1 flex-col gap-4 overflow-y-auto px-5 py-4">
            {draft && snapshot ? renderBody(draft, snapshot) : <p className={SETTINGS_HINT}>Chargement des réglages…</p>}
          </div>
        </div>
        <div className="flex items-center gap-1 border-t border-tily-line px-4 py-3">
          <button type="button" className={SETTINGS_ICON_BUTTON} aria-label={IMPORT} data-tip={IMPORT} onClick={onImport}>
            <Icon name={IconName.Pull} />
          </button>
          <button type="button" className={SETTINGS_ICON_BUTTON} aria-label={EXPORT} data-tip={EXPORT} onClick={onExport}>
            <Icon name={IconName.Push} />
          </button>
          <button type="button" className={SETTINGS_ICON_BUTTON} aria-label={REVEAL_FILES} aria-disabled={!snapshot} data-tip={REVEAL_FILES} onClick={handleRevealFiles}>
            <Icon name={IconName.Folder} />
          </button>
          <span role="status" className="ml-auto px-2 text-right text-[11px] text-tily-warning">
            {closeHeld && unsaved ? 'Modifications non enregistrées : Enregistrer, ou Annuler pour les abandonner.' : ''}
          </span>
          <button type="button" className={SETTINGS_SECONDARY} data-tip="Échap" onClick={onClose}>
            Annuler
          </button>
          <button type="button" className={`${SETTINGS_PRIMARY} ml-1`} aria-disabled={!draft || invalidNumber !== undefined} data-tip={invalidNumber ? `${invalidNumber.label} : entre ${invalidNumber.min} et ${invalidNumber.max}` : 'Ctrl+Entrée'} onClick={handleSave}>
            Enregistrer
          </button>
        </div>
      </div>
    </div>
  )
}
