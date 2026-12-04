import { burst, jump, type World } from './blobModel'

const OLA_STEP_MS = 180
const OLA_JUMP = 700
const OLA_SPARKS = 10

let requested: string[] | null = null
let pending: { paneId: string; at: number }[] = []

export const requestOla = (paneIds: string[]): void => {
  if (paneIds.length > 0) {
    requested = [...(requested ?? []), ...paneIds]
  }
}

export const runOla = (world: World, now: number): void => {
  if (requested) {
    const panes = new Set(requested)
    requested = null
    const ordered = world.blobs.filter((blob) => !blob.parent && panes.has(blob.paneId) && !blob.leaving && !blob.stored).sort((a, b) => a.x - b.x)
    pending = [...pending, ...ordered.map((blob, index) => ({ paneId: blob.paneId, at: now + index * OLA_STEP_MS }))]
  }
  if (pending.length === 0) {
    return
  }
  const due = pending.filter((entry) => entry.at <= now)
  pending = pending.filter((entry) => entry.at > now)
  due.forEach(({ paneId }) =>
    world.blobs
      .filter((blob) => !blob.parent && blob.paneId === paneId && !blob.leaving && !blob.stored && blob !== world.dragged)
      .forEach((blob) => {
        jump(world, blob, OLA_JUMP)
        burst(world, blob, OLA_SPARKS)
      }),
  )
}
