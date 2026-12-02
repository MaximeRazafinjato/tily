import { useEffect, useState } from 'react'
import { captureImage, forgetTaskCapture, reopenTaskCapture } from '../capture/taskCaptures'
import type { TaskCapture } from '../model/session'

interface TaskCapturesProps {
  workspaceId: string
  claudePane: string
  captures: TaskCapture[]
}

const SECTION = 'text-[11px] font-semibold text-tily-muted uppercase'

const timeOf = (iso: string): string => new Date(iso).toLocaleString('fr-FR', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' })

function CaptureThumbnail({ file }: { file: string }) {
  const [image, setImage] = useState<string | null>(null)
  const [missing, setMissing] = useState(false)

  useEffect(() => {
    let alive = true
    captureImage(file).then(
      (loaded) => alive && setImage(loaded),
      () => alive && setMissing(true),
    )
    return () => {
      alive = false
    }
  }, [file])

  if (missing) {
    return <span className="flex h-[54px] w-[86px] shrink-0 items-center justify-center rounded border border-tily-line text-[10px] text-tily-muted">disparue</span>
  }
  return image ? <img src={image} alt="" className="h-[54px] w-[86px] shrink-0 rounded border border-tily-line object-cover object-top" /> : <span className="h-[54px] w-[86px] shrink-0 rounded border border-tily-line bg-tily-paper" />
}

export function TaskCaptures({ workspaceId, claudePane, captures }: TaskCapturesProps) {
  if (captures.length === 0) {
    return null
  }
  return (
    <div data-task-captures="">
      <div className={SECTION}>Captures {captures.length}</div>
      <ul className="mt-1 flex flex-col gap-[6px]">
        {[...captures].reverse().map((capture) => (
          <li key={capture.file} data-task-capture={capture.file} className="group flex items-center gap-2">
            <button type="button" className="flex min-w-0 flex-1 cursor-pointer items-center gap-2 rounded text-left hover:bg-tily-green-hover" data-tip="Rouvrir pour l’annoter de nouveau ou la renvoyer à Claude" onClick={() => void reopenTaskCapture(claudePane, capture)}>
              <CaptureThumbnail file={capture.file} />
              <span className="min-w-0 flex-1">
                <span className="block truncate text-[12px] text-tily-ink">{capture.source}</span>
                <span className="block text-[11px] text-tily-muted">{timeOf(capture.atUtc)}</span>
              </span>
            </button>
            <button type="button" className="cursor-pointer rounded px-[4px] text-tily-muted opacity-0 group-hover:opacity-100 hover:text-tily-ink focus-visible:opacity-100" aria-label="Retirer de la tâche" data-tip="Retirer de la tâche (l’image reste dans les données de Tily)" onClick={() => forgetTaskCapture(workspaceId, capture.file)}>
              ✕
            </button>
          </li>
        ))}
      </ul>
    </div>
  )
}
