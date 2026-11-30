import { burst, jump, type World } from './blobModel'

const CELEBRATION_JUMP = 900
const CELEBRATION_SPARKS = 26

let requested = false

export const requestCelebration = (): void => {
  requested = true
}

export const celebrateRequested = (world: World): void => {
  if (!requested) {
    return
  }
  requested = false
  world.blobs
    .filter((blob) => !blob.leaving && !blob.stored && blob.exploded === 0 && blob !== world.dragged)
    .forEach((blob) => {
      jump(world, blob, CELEBRATION_JUMP)
      burst(world, blob, CELEBRATION_SPARKS)
    })
}
