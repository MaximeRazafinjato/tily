import { updateBeard } from './beardRope'
import { BlobMood, clamp, GRAVITY, impulse, jump, ParticleKind, randomBetween, type Blob, type World } from '../blobModel'

const FREEZE_START_S = 120
const FREEZE_FULL_S = 22 * 60
const CRASH_SPEED = 600
export const FROZEN_SNOW = 0.3
const SNOW_SHED_MIN = 0.06
const SLIDE_FRICTION = 1.4
const SLIDE_MIN_SPEED = 12
const ICE_KEEP = 0.65
const SEAT_SPEED = 260
const SEAT_CHANCE = 0.35
const SEAT_S = 1.2
const THROW_CHANCE_PER_S = 1 / 12
const FIGHT_THROW_PER_S = 1.4
const THROW_RANGE = 520
const FLIGHT_S = 0.75
const RETALIATE_S = 0.9
const SNOWBALL_LIFE_S = 3
const HIT_STRENGTH = 160
const STEAM_EVERY_S = 0.25

export const splashSnow = (world: World, x: number, y: number, count: number, size: number): void => {
  for (let index = 0; index < count; index++) {
    const angle = randomBetween(-Math.PI, 0)
    const speed = randomBetween(60, 260)
    world.particles.push({ kind: ParticleKind.Snow, x, y, vx: Math.cos(angle) * speed, vy: Math.sin(angle) * speed, life: 1, hue: 0, size: randomBetween(size * 0.5, size), lifetime: randomBetween(0.7, 1.2) })
  }
}

const shedSnow = (world: World, blob: Blob): void => {
  if (blob.snow >= SNOW_SHED_MIN) {
    splashSnow(world, blob.x, blob.y - blob.radius * 1.8, Math.round(6 + blob.snow * 18), Math.max(2, blob.radius * 0.14))
  }
  blob.snow = 0
}

export const crashSnow = (world: World, blob: Blob, speed: number): void => {
  if (world.winter && blob.snow > 0 && speed >= CRASH_SPEED) {
    blob.chill = 0
    shedSnow(world, blob)
  }
}

export const isFrozen = (blob: Blob): boolean => blob.snow >= FROZEN_SNOW

export const landOnIce = (world: World, blob: Blob, speed: number): number => {
  if (!world.winter) {
    return 0.2
  }
  if (Math.abs(speed) > SEAT_SPEED && Math.random() < SEAT_CHANCE && !blob.parent) {
    blob.seated = SEAT_S
  }
  return ICE_KEEP
}

export const slideOnIce = (world: World, blob: Blob, dt: number, x1: number, x2: number): void => {
  if (!world.winter || Math.abs(blob.vx) < SLIDE_MIN_SPEED) {
    return
  }
  blob.x += blob.vx * dt
  blob.vx *= Math.exp(-SLIDE_FRICTION * dt)
  if (blob.x < x1 || blob.x > x2) {
    blob.perch = null
  }
}

export const updateWinterBlob = (world: World, blob: Blob, dt: number): void => {
  updateBeard(world, blob, dt)
  blob.seated = Math.max(0, blob.seated - dt)
  if (blob.seated > 0) {
    blob.squash = Math.max(blob.squash, 0.22 * Math.min(1, blob.seated * 3))
  }
  blob.cheers = Math.max(0, blob.cheers - dt)
  if (blob.cheers > 0 && Math.random() < dt / STEAM_EVERY_S) {
    const side = blob.highFiveWith && blob.highFiveWith.x < blob.x ? -1 : 1
    world.particles.push({ kind: ParticleKind.Steam, x: blob.x + side * blob.radius * 0.95, y: blob.y - blob.radius * 2.1, vx: randomBetween(-8, 8), vy: -28, life: 1, hue: 0, size: blob.radius * 0.16, lifetime: 1.4 })
  }
  if (!world.winter) {
    blob.snow = 0
    return
  }
  if (blob.mood !== BlobMood.Idle || blob.parent) {
    blob.chill = 0
    if (blob.snow > 0) {
      shedSnow(world, blob)
    }
    return
  }
  if (blob.perch && blob !== world.dragged) {
    blob.chill += dt
    blob.snow = Math.max(blob.snow, Math.min(1, (blob.chill - FREEZE_START_S) / (FREEZE_FULL_S - FREEZE_START_S)))
  }
}

const canThrow = (world: World, blob: Blob): boolean =>
  !isFrozen(blob) && blob.mood === BlobMood.Idle && blob.perch !== null && !blob.stored && !blob.leaving && blob.exploded === 0 && blob.grow >= 1 && blob !== world.dragged && blob.idleTime < world.sleepAfter

const canFight = (world: World, blob: Blob): boolean =>
  blob.perch !== null && !blob.stored && !blob.leaving && blob.exploded === 0 && blob.grow >= 1 && blob !== world.dragged

const throwAt = (world: World, from: Blob, target: Blob): void => {
  const startX = from.x + Math.sign(target.x - from.x) * from.radius * 0.6
  const startY = from.y - from.radius * 1.4
  const endY = target.y - target.radius
  world.snowballs.push({
    x: startX,
    y: startY,
    vx: (target.x - startX) / FLIGHT_S,
    vy: (endY - startY - 0.5 * GRAVITY * FLIGHT_S * FLIGHT_S) / FLIGHT_S,
    from,
    life: SNOWBALL_LIFE_S,
  })
  from.poke = 0.4
  impulse(from, 5)
  from.idleTime = 0
}

const hitBlob = (world: World, x: number, y: number, except: Blob | null): Blob | undefined =>
  world.blobs.find((blob) => blob !== except && !blob.stored && blob.exploded === 0 && blob.grow >= 1 && Math.hypot(x - blob.x, y - (blob.y - blob.radius)) < blob.radius * 1.05)

export const strikeBlob = (world: World, blob: Blob, vx: number): void => {
  splashSnow(world, blob.x, blob.y - blob.radius * 1.2, 14, Math.max(2, blob.radius * 0.14))
  if (isFrozen(blob)) {
    return
  }
  blob.poke = 0.7
  blob.idleTime = 0
  impulse(blob, 9)
  blob.vx = Math.sign(vx || 1) * HIT_STRENGTH * 0.5
  jump(world, blob, 200)
}

const updateSnowballs = (world: World, dt: number): void => {
  world.snowballs = world.snowballs.filter((ball) => {
    ball.life -= dt
    ball.vy += GRAVITY * dt
    ball.x += ball.vx * dt
    ball.y += ball.vy * dt
    const target = hitBlob(world, ball.x, ball.y, ball.from)
    if (target) {
      burstSnowball(world, ball.x, ball.y, ball.vx, ball.vy)
      strikeBlob(world, target, ball.vx)
      if (world.snowFight > 0 || canThrow(world, target) || target.mood === BlobMood.Idle) {
        target.retaliate = ball.from
        target.retaliateTimer = RETALIATE_S
      }
      return false
    }
    const floor = world.perches.find((perch) => ball.x >= perch.x1 && ball.x <= perch.x2 && ball.y >= perch.y && ball.y - ball.vy * dt <= perch.y)
    if (floor || ball.y > world.height || ball.x < 0 || ball.x > world.width || ball.life <= 0) {
      burstSnowball(world, clamp(ball.x, 0, world.width), Math.min(ball.y, world.height), ball.vx, ball.vy)
      return false
    }
    return true
  })
}

const startFights = (world: World, dt: number): void => {
  const fighting = world.snowFight > 0
  const throwers = world.blobs.filter((blob) => (fighting ? canFight(world, blob) : canThrow(world, blob)))
  throwers.forEach((blob) => {
    if (fighting) {
      blob.idleTime = 0
      blob.vx = 0
      blob.hopTimer = Math.max(blob.hopTimer, 0.3)
    }
    if (blob.retaliate) {
      blob.retaliateTimer -= dt
      if (blob.retaliateTimer <= 0) {
        const target = blob.retaliate
        blob.retaliate = null
        if (throwers.includes(target) && Math.random() < 0.7) {
          throwAt(world, blob, target)
        }
      }
      return
    }
    if (Math.random() >= dt * (fighting ? FIGHT_THROW_PER_S : THROW_CHANCE_PER_S)) {
      return
    }
    const target = throwers.filter((other) => other !== blob && (fighting || Math.abs(other.x - blob.x) < THROW_RANGE) && Math.abs(other.x - blob.x) > blob.radius * 3).sort(() => Math.random() - 0.5)[0]
    if (target) {
      throwAt(world, blob, target)
    }
  })
}

export const updateWinterWorld = (world: World, dt: number): void => {
  if (!world.winter) {
    world.snowballs = []
    world.snowFight = 0
    return
  }
  world.snowFight = Math.max(0, world.snowFight - dt)
  startFights(world, dt)
  updateSnowballs(world, dt)
}

export const burstSnowball = (world: World, x: number, y: number, vx: number, vy: number): void => {
  const heading = Math.atan2(-vy, -vx)
  for (let index = 0; index < 26; index++) {
    const angle = heading + randomBetween(-1.4, 1.4)
    const speed = randomBetween(80, 360)
    world.particles.push({ kind: ParticleKind.Snow, x, y, vx: Math.cos(angle) * speed, vy: Math.sin(angle) * speed - 60, life: 1, hue: 0, size: randomBetween(1.8, 4.6), lifetime: randomBetween(0.5, 1.1) })
  }
  for (let index = 0; index < 8; index++) {
    const angle = randomBetween(0, Math.PI * 2)
    world.particles.push({ kind: ParticleKind.Glitter, x, y, vx: Math.cos(angle) * 120, vy: Math.sin(angle) * 120 - 40, life: 1, hue: 0, size: randomBetween(4, 6.5), lifetime: 0.9 })
  }
  world.particles.push({ kind: ParticleKind.Splat, x, y, vx: 0, vy: 0, life: 1, hue: 0, size: 14, lifetime: 0.6 })
}

export const snowballHit = (world: World, x: number, y: number, vx: number): boolean => {
  const target = hitBlob(world, x, y, null)
  if (!target) {
    return false
  }
  strikeBlob(world, target, vx)
  return true
}
