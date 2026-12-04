import { impulse, randomBetween, starBurst, type Blob, type World } from './blobModel'
import { colorOf } from './blobFigure'

const HOVER_MARGIN = 14
const HOVER_SCALE = 3.2
const CORNER_OFFSET = 22
const STORE_STAGGER_S = 0.1
const SHRINK_S = 0.2
const SPARK_S = 0.4
const SPARK_ARC = 50
const SPARK_STARS = 10
const PULSE_SCALE = 0.45
const PULSE_DECAY = 4

export const placeBasket = (world: World, anchor: Element | null): void => {
  const rect = anchor?.getBoundingClientRect()
  world.basket.x = (rect?.left ?? 0) + CORNER_OFFSET
  world.basket.y = (rect?.bottom ?? world.height) - CORNER_OFFSET
}

export const insideBasket = (world: World, x: number, y: number): boolean =>
  Math.hypot(x - world.basket.x, y - world.basket.y) < world.basket.radius * world.basket.scale + HOVER_MARGIN

export const updateBasket = (world: World): void => {
  const { basket, pointer } = world
  basket.hover = insideBasket(world, pointer.x, pointer.y)
  basket.scale += (((world.dragged || world.ball?.held) && basket.hover ? HOVER_SCALE : 1) + basket.pulse * PULSE_SCALE - basket.scale) * 0.2
}

export const storeBlob = (blob: Blob): void => {
  ;[blob, ...blob.children].forEach((member) => {
    member.stored = true
    member.perch = null
  })
}

export const recallAll = (world: World): void => {
  world.blobs
    .filter((blob) => !blob.parent && !blob.stored && blob.storing === null && !blob.leaving && blob.exploded === 0 && blob !== world.dragged)
    .forEach((blob, index) => {
      blob.storing = -index * STORE_STAGGER_S
    })
}

const poof = (world: World, blob: Blob): void => {
  blob.storing = null
  starBurst(world, blob, SPARK_STARS)
  const y = blob.y - blob.radius
  world.storeSparks.push({ x: blob.x, y, fromX: blob.x, fromY: y, progress: 0, color: colorOf(blob) })
  storeBlob(blob)
}

export const updateStoring = (world: World, dt: number): void => {
  const { basket } = world
  basket.pulse = Math.max(0, basket.pulse - dt * PULSE_DECAY)
  world.blobs.forEach((blob) => {
    if (blob.storing === null) {
      return
    }
    if (blob.leaving || blob.exploded > 0 || blob === world.dragged) {
      blob.storing = null
      return
    }
    blob.storing += dt
    if (blob.storing < 0) {
      return
    }
    const shrink = Math.min(1, blob.storing / SHRINK_S)
    blob.grow = 1 - shrink
    blob.squash = 0.2 * Math.sin(Math.PI * shrink)
    if (shrink >= 1) {
      poof(world, blob)
    }
  })
  world.storeSparks = world.storeSparks.filter((spark) => {
    spark.progress = Math.min(1, spark.progress + dt / SPARK_S)
    const ease = spark.progress * spark.progress
    spark.x = spark.fromX + (basket.x - spark.fromX) * ease
    spark.y = spark.fromY + (basket.y - spark.fromY) * ease - Math.sin(Math.PI * spark.progress) * SPARK_ARC
    if (spark.progress < 1) {
      return true
    }
    basket.pulse = 1
    return false
  })
}

export const releaseStored = (world: World): void => {
  world.blobs
    .filter((blob) => blob.stored || blob.storing !== null)
    .forEach((blob) => {
      blob.storing = null
      blob.stored = false
      blob.x = world.basket.x
      blob.y = world.basket.y
      blob.vx = randomBetween(40, 420)
      blob.vy = randomBetween(-950, -650)
      impulse(blob, -8)
    })
}
