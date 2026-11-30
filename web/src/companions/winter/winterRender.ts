import { ParticleKind, type Blob, type Particle, type World } from '../blobModel'
import { densify, drawClayParts, puff, ring, roundedBox, star, type ClayPart } from '../cosmetics/clayShapes'

const SNOW = '#ffffff'
const SNOW_SHADE = '#dfe8f5'
const PUDDLE = '#cfe3f7'
const GLITTER = ['#ffd84a', '#ffffff', '#ff8aa8', '#8ad8ff']
const STOCKING = '#e0404a'
const STOCKING_HEEL = '#b8303c'
const CUFF = '#ffffff'
const COAL = '#2a2633'
const CARROT = '#ff8a3a'
const HOOK = '#c9cdd8'

const flake = (context: CanvasRenderingContext2D, x: number, y: number, size: number, angle: number): void => {
  context.save()
  context.translate(x, y)
  context.rotate(angle)
  context.strokeStyle = SNOW
  context.lineWidth = Math.max(1, size * 0.28)
  context.lineCap = 'round'
  context.beginPath()
  for (let arm = 0; arm < 6; arm++) {
    const turn = (arm / 6) * Math.PI * 2
    context.moveTo(0, 0)
    context.lineTo(Math.cos(turn) * size, Math.sin(turn) * size)
  }
  context.stroke()
  context.restore()
}

const SNOW_SHADE_SOFT = '#dce8f8'
const SPLAT: [number, number][] = Array.from({ length: 14 }, (_, index) => {
  const angle = (index / 14) * Math.PI * 2
  const reach = index % 2 ? 0.55 : 1
  return [Math.cos(angle) * reach, Math.sin(angle) * reach]
})

const snowChunk = (context: CanvasRenderingContext2D, x: number, y: number, size: number): void => {
  context.fillStyle = SNOW_SHADE_SOFT
  context.beginPath()
  context.arc(x, y, size, 0, Math.PI * 2)
  context.fill()
  context.fillStyle = SNOW
  context.beginPath()
  context.arc(x - size * 0.22, y - size * 0.22, size * 0.78, 0, Math.PI * 2)
  context.fill()
}

const sparkle = (context: CanvasRenderingContext2D, x: number, y: number, size: number, color: string): void => {
  context.fillStyle = color
  context.beginPath()
  context.moveTo(x, y - size)
  context.quadraticCurveTo(x, y, x + size, y)
  context.quadraticCurveTo(x, y, x, y + size)
  context.quadraticCurveTo(x, y, x - size, y)
  context.quadraticCurveTo(x, y, x, y - size)
  context.fill()
}

export const drawWinterParticle = (context: CanvasRenderingContext2D, world: World, particle: Particle): boolean => {
  if (particle.kind === ParticleKind.Snow) {
    snowChunk(context, particle.x, particle.y, particle.size * (0.55 + 0.45 * particle.life))
    return true
  }
  if (particle.kind === ParticleKind.Splat) {
    const grow = 1 + (1 - particle.life) * 0.5
    context.save()
    context.translate(particle.x, particle.y)
    context.scale(grow, grow * 0.8)
    context.beginPath()
    SPLAT.forEach(([px, py], index) => {
      const next = SPLAT[(index + 1) % SPLAT.length]
      const mid: [number, number] = [((px + next[0]) / 2) * particle.size, ((py + next[1]) / 2) * particle.size]
      if (index === 0) {
        context.moveTo(mid[0], mid[1])
      }
      context.quadraticCurveTo(next[0] * particle.size, next[1] * particle.size, ((next[0] + SPLAT[(index + 2) % SPLAT.length][0]) / 2) * particle.size, ((next[1] + SPLAT[(index + 2) % SPLAT.length][1]) / 2) * particle.size)
    })
    context.closePath()
    context.fillStyle = SNOW
    context.fill()
    context.lineWidth = 1.5
    context.strokeStyle = 'rgba(26, 21, 48, 0.55)'
    context.stroke()
    context.restore()
    return true
  }
  if (particle.kind === ParticleKind.Steam) {
    context.fillStyle = 'rgba(255, 255, 255, 0.5)'
    context.beginPath()
    context.arc(particle.x + Math.sin(particle.life * 9) * 3, particle.y, particle.size * (1.6 - particle.life), 0, Math.PI * 2)
    context.fill()
    return true
  }
  if (particle.kind === ParticleKind.Glitter || (world.winter && particle.kind === ParticleKind.Drop)) {
    const index = Math.abs(Math.floor(particle.x * 0.7 + particle.y)) % GLITTER.length
    if (particle.kind === ParticleKind.Drop && particle.size > 3) {
      flake(context, particle.x, particle.y, particle.size * 1.3, particle.life * 4)
    } else {
      sparkle(context, particle.x, particle.y, particle.size * (0.6 + 0.4 * Math.abs(Math.sin(particle.life * 12))), GLITTER[index])
    }
    return true
  }
  return false
}

export const drawWinterStain = (context: CanvasRenderingContext2D, world: World, particle: Particle): boolean => {
  if (!world.winter || particle.kind !== ParticleKind.Stain) {
    return false
  }
  context.globalAlpha = Math.min(1, particle.life * 1.5) * 0.8
  context.fillStyle = PUDDLE
  context.beginPath()
  context.ellipse(particle.x, particle.y, particle.size, particle.size * 0.5, 0, 0, Math.PI * 2)
  ;(particle.spots ?? []).forEach(([dx, dy, size]) => {
    context.moveTo(particle.x + dx + size, particle.y + dy)
    context.arc(particle.x + dx, particle.y + dy, size, 0, Math.PI * 2)
  })
  context.fill()
  return true
}

export const drawMeltedSnowman = (context: CanvasRenderingContext2D, blob: Blob): void => {
  if (!blob.tomb) {
    return
  }
  const size = Math.max(14, blob.radius * 0.8)
  const { x, y, alpha } = blob.tomb
  context.save()
  context.globalAlpha = Math.max(0, Math.min(1, alpha))
  context.translate(x, y)
  const parts: ClayPart[] = [
    { points: puff(0, -0.12, 1.25, 0.28, 9, 0.12), fill: PUDDLE },
    { points: puff(0, -0.42, 0.72, 0.42, 7, 0.1), fill: SNOW },
    { points: puff(0.1, -0.92, 0.4, 0.3, 6, 0.1), fill: SNOW_SHADE },
    { points: densify([[0.18, -0.92], [0.62, -0.78], [0.2, -0.82]]), fill: CARROT, lineScale: 0.6 },
    ...[[-0.4, -0.3], [0.2, -0.36], [-0.05, -0.15]].map(([px, py]): ClayPart => ({ points: ring(px, py, 0.08, 0.08, 8), fill: COAL, lineScale: 0.4 })),
  ]
  drawClayParts(context, parts, 0, size)
  context.restore()
}

export const drawStocking = (context: CanvasRenderingContext2D, world: World): void => {
  const { basket } = world
  const size = basket.radius * basket.scale * 1.9
  const swing = Math.sin(world.clock * 1.6) * 0.06 * (basket.hover ? 2 : 1)
  context.save()
  context.translate(basket.x, basket.y - size * 0.55)
  context.rotate(swing)
  const stored = world.blobs.filter((blob) => blob.stored && !blob.parent && !blob.leaving)
  const peeking: ClayPart[] = stored.slice(0, 4).map((blob, index): ClayPart => {
    const offset = (index - (Math.min(4, stored.length) - 1) / 2) * 0.32
    return { points: ring(offset, -0.08 - Math.abs(Math.sin(world.clock * 2 + index)) * 0.08, 0.17, 0.17, 10), fill: `hsl(${blob.hue}, 85%, 64%)`, lineScale: 0.5 }
  })
  const parts: ClayPart[] = [
    { stroke: [[0, -0.5], [0, -0.22]], color: HOOK, width: 0.08 },
    ...peeking,
    { points: densify([[-0.5, 0.08], [0.42, 0.08], [0.44, 0.9], [0.86, 1.08], [0.92, 1.38], [0.6, 1.5], [-0.12, 1.36], [-0.5, 1.1]]), fill: STOCKING },
    { points: puff(0.56, 1.3, 0.3, 0.2, 5, 0.08), fill: STOCKING_HEEL, lineScale: 0.5 },
    { points: roundedBox(-0.62, -0.18, 0.56, 0.24, 0.12), fill: CUFF },
    { points: star(-0.05, 0.72, 0.18), fill: '#ffd84a', lineScale: 0.5 },
  ]
  context.globalAlpha = 0.65 + Math.min(0.35, (basket.scale - 1) * 0.3)
  drawClayParts(context, parts, world.clock, size)
  context.restore()
}

export const drawSnowball = (context: CanvasRenderingContext2D, x: number, y: number, radius: number, alpha: number): void => {
  context.save()
  context.globalAlpha = alpha
  context.translate(x, y)
  drawClayParts(
    context,
    [
      { points: puff(0, 0, 1, 0.94, 7, 0.07), fill: SNOW },
      { points: puff(0.22, 0.26, 0.55, 0.48, 5, 0.12), fill: SNOW_SHADE, noLine: true },
      { points: ring(-0.34, -0.36, 0.2, 0.13, 8), fill: '#ffffff', noLine: true },
      { points: ring(0.38, -0.1, 0.07, 0.07, 6), fill: SNOW_SHADE, noLine: true },
    ],
    0,
    radius,
  )
  context.restore()
}

export const drawSnowballs = (context: CanvasRenderingContext2D, world: World): void => {
  world.snowballs.forEach((ball) => drawSnowball(context, ball.x, ball.y, 5.5, 1))
}
