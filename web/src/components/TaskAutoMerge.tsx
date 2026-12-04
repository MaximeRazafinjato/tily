import { useCallback, useEffect, useState } from 'react'
import type { ForgeAutoMerge, MergeRequest } from '../bridge/forgeMessages'
import type { LightItem } from '../model/greenLight'
import { changeAutoMerge, loadAutoMerge } from '../task/taskAutoMerge'

interface TaskAutoMergeProps {
  path: string
  branch: string
  mergeRequest: MergeRequest
  blocker: LightItem | null
}

const REFRESH_MS = 60_000
const SMALL = 'shrink-0 cursor-pointer rounded border border-tily-line px-[6px] py-[1px] text-[11px] text-tily-ink hover:bg-tily-green-hover disabled:cursor-default disabled:opacity-50 disabled:hover:bg-transparent'
const PRIMARY = 'shrink-0 cursor-pointer rounded border border-tily-green px-[6px] py-[1px] text-[11px] text-tily-green-deep hover:bg-tily-green-soft disabled:cursor-default disabled:opacity-50'

export function TaskAutoMerge({ path, branch, mergeRequest, blocker }: TaskAutoMergeProps) {
  const [autoMerge, setAutoMerge] = useState<ForgeAutoMerge | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [confirming, setConfirming] = useState(false)
  const [busy, setBusy] = useState(false)
  const { number, reference } = mergeRequest

  const refresh = useCallback(
    () =>
      loadAutoMerge(path, number).then(
        (loaded) => {
          setAutoMerge(loaded)
          setError(null)
        },
        (failure: Error) => setError(failure.message),
      ),
    [path, number],
  )

  useEffect(() => {
    void refresh()
    const timer = window.setInterval(() => void refresh(), REFRESH_MS)
    return () => window.clearInterval(timer)
  }, [refresh])

  const change = (enabled: boolean) => {
    setBusy(true)
    setConfirming(false)
    changeAutoMerge(path, branch, number, enabled)
      .then(
        (changed) => {
          setAutoMerge(changed)
          setError(null)
        },
        (failure: Error) => setError(failure.message),
      )
      .finally(() => setBusy(false))
  }
  const handleAsk = () => setConfirming(true)
  const handleCancel = () => setConfirming(false)
  const handleEnable = () => change(true)
  const handleDisable = () => change(false)

  if (!autoMerge && !error) {
    return null
  }
  return (
    <div data-auto-merge={autoMerge?.enabled ? 'on' : 'off'} className="mt-[6px] border-t border-tily-line pt-[6px] text-[12px]">
      {autoMerge && !autoMerge.allowed && <p className="text-tily-muted">{autoMerge.reason}</p>}
      {autoMerge?.allowed && autoMerge.enabled && (
        <div className="flex items-center gap-2">
          <span className="min-w-0 flex-1 text-tily-green-deep" data-tip={`${reference} sera fusionnée dès que la CI et les approbations requises le permettront`}>✓ Fusion automatique : {reference}</span>
          <button type="button" className={SMALL} disabled={busy} onClick={handleDisable}>
            Désactiver
          </button>
        </div>
      )}
      {autoMerge?.allowed && !autoMerge.enabled && !confirming && (
        <button type="button" className={PRIMARY} disabled={busy || blocker !== null} data-tip={blocker ? `Pas encore : ${blocker.label}` : 'La forge fusionne après la CI et les approbations'} onClick={handleAsk}>
          Fusionner quand tout est vert
        </button>
      )}
      {autoMerge?.allowed && !autoMerge.enabled && confirming && (
        <div className="flex flex-col gap-[6px]">
          <p className="text-tily-ink" data-tip="Dès que la CI et les approbations requises le permettent, tout de suite si c’est déjà le cas">La forge fusionnera {reference} dès que possible.</p>
          <div className="flex gap-2">
            <button type="button" className={PRIMARY} onClick={handleEnable}>
              Activer la fusion automatique
            </button>
            <button type="button" className={SMALL} onClick={handleCancel}>
              Annuler
            </button>
          </div>
        </div>
      )}
      {error && <p className="mt-1 text-tily-error">{error}</p>}
    </div>
  )
}
