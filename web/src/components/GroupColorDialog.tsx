import { useEffect, useRef, type PointerEvent } from 'react'
import { closeColorDialog } from '../appearance/appearanceActions'
import { setGroupColor } from '../groups/workspaceGroupActions'
import { findGroup } from '../model/workspaceGroups'
import { useAppearanceStore } from '../store/appearanceStore'
import { useSessionStore } from '../store/sessionStore'
import { AccentSwatches } from './AccentSwatches'
import { keepTabInside } from './focusTrap'
import { InfoTip } from './InfoTip'
import { SETTINGS_PRIMARY } from './settingsStyles'

interface GroupColorDialogProps {
  groupId: string
}

const GROUP_TIP = 'Colore le titre et le rail du groupe, et surligne les workspaces du groupe qui n’ont pas leur propre couleur, avant celle de leur projet.'

export function GroupColorDialog({ groupId }: GroupColorDialogProps) {
  const presets = useAppearanceStore((store) => store.accentPresets)
  const group = useSessionStore((store) => (store.session ? findGroup(store.session, groupId) : undefined))
  const closeRef = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    closeRef.current?.focus()
    const handleDocumentKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        event.preventDefault()
        closeColorDialog()
      }
    }
    document.addEventListener('keydown', handleDocumentKeyDown)
    return () => document.removeEventListener('keydown', handleDocumentKeyDown)
  }, [])

  if (!group) {
    return null
  }
  const title = `Couleur du groupe « ${group.name} »`
  const handleBackdropPointerDown = (event: PointerEvent<HTMLDivElement>) => {
    if (event.target === event.currentTarget) {
      closeColorDialog()
    }
  }
  const handleColorChange = (color: string | undefined) => setGroupColor(groupId, color)

  return (
    <div className="absolute inset-0 z-40 flex items-start justify-center bg-tily-paper/60 pt-[12vh]" onPointerDown={handleBackdropPointerDown}>
      <div role="dialog" aria-label={title} className="flex w-[460px] max-w-[94vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl" onKeyDown={keepTabInside}>
        <div className="flex items-center gap-1.5 border-b border-tily-line px-4 py-3">
          <h2 className="min-w-0 truncate text-[15px] font-semibold text-tily-ink">{title}</h2>
          <InfoTip text={GROUP_TIP} />
        </div>
        <div className="flex flex-col gap-3 px-4 py-4">
          <AccentSwatches presets={presets} value={group.color} fallbackLabel="Aucune" onChange={handleColorChange} />
        </div>
        <div className="flex items-center justify-end border-t border-tily-line px-4 py-3">
          <button ref={closeRef} type="button" className={SETTINGS_PRIMARY} data-tip="Échap" onClick={closeColorDialog}>
            Fermer
          </button>
        </div>
      </div>
    </div>
  )
}
