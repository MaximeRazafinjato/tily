import { useEffect, useState, type ChangeEvent, type KeyboardEvent } from 'react'
import { copyCapture, cropPicture, sendCapture, useCaptureStore, type CaptureDraft, type CapturePicture } from '../capture/captureActions'
import { CAPTURE_COLORS, clampBox, markersOf, shiftShape, ShapeKind, type CaptureBox, type CaptureShape } from '../capture/captureShapes'
import { CaptureSurface } from './CaptureSurface'

const TITLE = 'Capture annotée'
const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px] disabled:cursor-default disabled:opacity-50'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`
const TOOL = 'cursor-pointer rounded border px-[10px] py-[3px] text-[12px]'

const TOOLS: { tool: ShapeKind; label: string; tip: string }[] = [
  { tool: ShapeKind.Marker, label: '● Repère', tip: 'Cliquer pour poser un repère numéroté, puis écrire sa note' },
  { tool: ShapeKind.Frame, label: '▭ Cadre', tip: 'Glisser pour encadrer une zone' },
  { tool: ShapeKind.Arrow, label: '↗ Flèche', tip: 'Glisser du départ vers la pointe' },
  { tool: ShapeKind.Text, label: 'T Texte', tip: 'Cliquer pour écrire sur l’image, Entrée pour poser le texte' },
  { tool: ShapeKind.Mask, label: '▦ Masquer', tip: 'Glisser pour masquer une donnée sensible avant l’envoi' },
  { tool: ShapeKind.Crop, label: '⬚ Recadrer', tip: 'Glisser pour ne garder que cette zone (Ctrl+Z pour revenir)' },
]

interface EditorState {
  picture: CapturePicture
  shapes: CaptureShape[]
}

const closeEditor = () => useCaptureStore.getState().close()

function CaptureEditorContent({ draft }: { draft: CaptureDraft }) {
  const [tool, setTool] = useState(ShapeKind.Marker)
  const [color, setColor] = useState(CAPTURE_COLORS[0].value)
  const [state, setState] = useState<EditorState>(() => ({ picture: { image: draft.image, width: draft.width, height: draft.height }, shapes: [] }))
  const [past, setPast] = useState<EditorState[]>([])
  const [sending, setSending] = useState(false)
  const { picture, shapes } = state
  const markers = markersOf(shapes)
  const shown: CaptureDraft = { ...draft, ...picture }

  useEffect(() => {
    document.querySelector<HTMLElement>('[data-capture-editor]')?.focus()
  }, [])

  const commit = (next: EditorState) => {
    setPast((current) => [...current, state])
    setState(next)
  }
  const handleAdd = (shape: CaptureShape) => commit({ picture, shapes: [...shapes, shape] })
  const handleCrop = async (dragged: CaptureBox) => {
    const box = clampBox(dragged, picture.width, picture.height)
    if (box) {
      commit({ picture: await cropPicture(picture, box), shapes: shapes.map((shape) => shiftShape(shape, -box.x, -box.y)) })
      setTool(ShapeKind.Marker)
    }
  }
  const handleUndo = () => {
    const previous = past.at(-1)
    if (previous) {
      setPast((current) => current.slice(0, -1))
      setState(previous)
    }
  }
  const handleNote = (marker: CaptureShape) => (event: ChangeEvent<HTMLTextAreaElement>) =>
    setState((current) => ({ ...current, shapes: current.shapes.map((shape) => (shape === marker && shape.kind === ShapeKind.Marker ? { ...shape, note: event.target.value } : shape)) }))
  const handleCopy = () => void copyCapture(shown, shapes)
  const handleSend = async () => {
    setSending(true)
    if (await sendCapture(shown, shapes)) {
      closeEditor()
    } else {
      setSending(false)
    }
  }
  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>) => {
    if (event.key === 'Escape') {
      event.preventDefault()
      closeEditor()
    } else if (event.key === 'z' && event.ctrlKey && !(event.target as HTMLElement).closest('textarea, input')) {
      event.preventDefault()
      handleUndo()
    }
  }

  return (
    <div className="absolute inset-0 z-40 flex items-center justify-center bg-tily-paper/70">
      <div role="dialog" aria-label={TITLE} tabIndex={-1} data-capture-editor="" className="flex max-h-[92vh] w-[1180px] max-w-[96vw] flex-col rounded-lg border border-tily-line bg-tily-panel shadow-xl outline-none" onKeyDown={handleKeyDown}>
        <div className="flex items-center gap-2 border-b border-tily-line px-4 py-2">
          <h2 className="mr-3 text-[14px] font-semibold text-tily-ink">{TITLE}</h2>
          <div role="radiogroup" aria-label="Outil" className="flex gap-1">
            {TOOLS.map((entry) => (
              <button
                key={entry.tool}
                type="button"
                role="radio"
                aria-checked={tool === entry.tool}
                data-tip={entry.tip}
                className={`${TOOL} ${tool === entry.tool ? 'border-tily-green bg-tily-green-soft text-tily-ink' : 'border-tily-line text-tily-ink-soft hover:bg-tily-green-hover'}`}
                onClick={() => setTool(entry.tool)}
              >
                {entry.label}
              </button>
            ))}
          </div>
          <div role="radiogroup" aria-label="Couleur" className="ml-2 flex items-center gap-1" data-tip="Couleur du cadre, de la flèche et du texte">
            {CAPTURE_COLORS.map((entry) => (
              <button
                key={entry.value}
                type="button"
                role="radio"
                aria-checked={color === entry.value}
                aria-label={entry.name}
                className={`h-[16px] w-[16px] cursor-pointer rounded-full ${color === entry.value ? 'outline-2 outline-offset-2 outline-tily-ink' : ''}`}
                style={{ backgroundColor: entry.value }}
                onClick={() => setColor(entry.value)}
              />
            ))}
          </div>
          <button type="button" className={`${TOOL} border-tily-line text-tily-ink-soft hover:bg-tily-green-hover`} data-tip="Annuler la dernière forme ou le dernier recadrage (Ctrl+Z)" disabled={past.length === 0} onClick={handleUndo}>
            ↶
          </button>
          <span className="flex-1 truncate text-right text-[11px] text-tily-muted">{draft.source}</span>
        </div>
        <div className="flex min-h-0 flex-1">
          <div className="flex min-w-0 flex-1 items-start justify-center overflow-auto bg-tily-paper p-3">
            <CaptureSurface image={picture.image} width={picture.width} height={picture.height} tool={tool} color={color} shapes={shapes} onAdd={handleAdd} onCrop={(box) => void handleCrop(box)} />
          </div>
          <aside aria-label="Repères" className="flex w-[300px] shrink-0 flex-col border-l border-tily-line">
            <div className="px-3 pt-3 pb-1 text-[11px] font-semibold text-tily-muted uppercase">Repères {markers.length}</div>
            <div className="flex min-h-0 flex-1 flex-col gap-2 overflow-y-auto px-3 pb-3">
              {markers.length === 0 && <p className="text-[12px] text-tily-muted">Cliquez sur l’image pour poser un repère numéroté ; sa note fera partie du message.</p>}
              {markers.map((marker, index) => (
                <label key={index} className="flex items-start gap-2">
                  <span className="mt-1 flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-tily-green text-[11px] font-bold text-white">{index + 1}</span>
                  <textarea rows={2} aria-label={`Note du repère ${index + 1}`} className="min-w-0 flex-1 resize-y rounded border border-tily-line bg-tily-paper px-2 py-1 text-[12px] text-tily-ink outline-none focus:border-tily-green" value={marker.note} onChange={handleNote(marker)} />
                </label>
              ))}
            </div>
            <div className="flex flex-wrap justify-end gap-2 border-t border-tily-line px-3 py-2">
              <button type="button" className={SECONDARY} onClick={closeEditor}>
                Fermer
              </button>
              <button type="button" className={SECONDARY} onClick={handleCopy}>
                Copier l’image
              </button>
              <button type="button" className={PRIMARY} disabled={sending} onClick={() => void handleSend()}>
                {sending ? 'Enregistrement…' : 'Envoyer à Claude…'}
              </button>
            </div>
          </aside>
        </div>
      </div>
    </div>
  )
}

export function CaptureEditor() {
  const draft = useCaptureStore((state) => state.draft)
  return draft ? <CaptureEditorContent draft={draft} /> : null
}
