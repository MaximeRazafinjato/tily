import { pick, randomBetween } from '../../blobModel'
import { CompanionTrail } from '../cosmeticCatalog'
import { clayLine, drawClayShape, TAU } from '../clayShapes'
import type { TrailKind } from '../trailEffects'

const fade = (life: number, speed = 1.6): number => Math.min(1, life * speed)

const BULBS = ['#ff5a5a', '#ffd84a', '#5ad87a', '#5ab4ff', '#c77dff']
const RIBBONS = ['#e0404a', '#ffd84a', '#5ab4ff', '#3fae5a']

const drawFlake = (context: CanvasRenderingContext2D, x: number, y: number, size: number, rotation: number, alpha: number): void => {
  context.save()
  context.globalAlpha = alpha
  context.translate(x, y)
  context.rotate(rotation)
  context.strokeStyle = '#ffffff'
  context.lineWidth = Math.max(1, size * 0.22)
  context.lineCap = 'round'
  context.beginPath()
  for (let arm = 0; arm < 6; arm++) {
    const angle = (arm * TAU) / 6
    const tipX = Math.cos(angle) * size
    const tipY = Math.sin(angle) * size
    context.moveTo(0, 0)
    context.lineTo(tipX, tipY)
    context.moveTo(tipX * 0.55 + Math.cos(angle + 0.8) * size * 0.3, tipY * 0.55 + Math.sin(angle + 0.8) * size * 0.3)
    context.lineTo(tipX * 0.55, tipY * 0.55)
    context.lineTo(tipX * 0.55 + Math.cos(angle - 0.8) * size * 0.3, tipY * 0.55 + Math.sin(angle - 0.8) * size * 0.3)
  }
  context.stroke()
  context.restore()
}

const CANE_LAYERS: [string, number, number][] = [['#1a1530', 0.34, 0], ['#ffffff', 0.34, 0], ['#e0404a', 0.34, 0.16]]

const drawCandyCane = (context: CanvasRenderingContext2D, x: number, y: number, size: number, rotation: number, alpha: number, line: number): void => {
  context.save()
  context.globalAlpha = alpha
  context.translate(x, y)
  context.rotate(rotation)
  CANE_LAYERS.forEach(([color, width, dash], index) => {
    context.strokeStyle = color
    context.lineWidth = size * width + (index === 0 ? line * 2 : 0)
    context.lineCap = dash ? 'butt' : 'round'
    context.setLineDash(dash ? [size * dash, size * dash] : [])
    context.beginPath()
    context.moveTo(0, size)
    context.lineTo(0, -size * 0.3)
    context.arc(size * 0.32, -size * 0.3, size * 0.32, Math.PI, 0)
    context.lineTo(size * 0.64, -size * 0.1)
    context.stroke()
  })
  context.restore()
}

export const WINTER_TRAILS: Partial<Record<CompanionTrail, TrailKind>> = {
  [CompanionTrail.Snowflakes]: {
    rate: 9,
    spawn: (blob, back, center, direction) => ({ x: back, y: center + randomBetween(-0.6, 0.4) * blob.radius, vx: -direction * randomBetween(5, 20), vy: randomBetween(10, 30), life: randomBetween(1.4, 2), size: blob.radius * randomBetween(0.18, 0.3), spin: randomBetween(-1.5, 1.5) }),
    draw: (context, particle, life) => drawFlake(context, particle.x + Math.sin(particle.life * 3 + particle.seed) * 4, particle.y, particle.size, particle.rotation, fade(life)),
  },
  [CompanionTrail.Glitter]: {
    rate: 16,
    spawn: (blob, back, center, direction) => ({ x: back, y: center + randomBetween(-0.5, 0.5) * blob.radius, vx: -direction * randomBetween(0, 20), vy: randomBetween(-15, 5), gravity: 60, life: randomBetween(0.7, 1.2), size: blob.radius * randomBetween(0.05, 0.1), spin: randomBetween(-6, 6), color: pick(['#ffd84a', '#fff3a0', '#ffffff', '#ffb0c8']) }),
    draw: (context, particle, life) => {
      const flash = 0.5 + 0.5 * Math.sin(particle.life * 22 + particle.seed)
      drawClayShape(context, [[0, -1], [0.5, 0], [0, 1], [-0.5, 0]], particle.x, particle.y, particle.size * (0.6 + flash * 0.6), particle.rotation, particle.color, fade(life) * (0.5 + flash * 0.5), 0)
    },
  },
  [CompanionTrail.Garland]: {
    rate: 5,
    spawn: (blob, back, center) => ({ x: back, y: center + blob.radius * 0.2 + Math.sin(blob.clock * 6) * blob.radius * 0.25, life: 1.6, size: blob.radius * 0.2, color: pick(BULBS) }),
    draw: (context, particle, life, radius) => {
      const blink = Math.sin(particle.life * 9 + particle.seed) > 0 ? 1 : 0.45
      context.save()
      context.globalAlpha = fade(life, 1.4)
      context.fillStyle = particle.color
      context.shadowColor = particle.color
      context.shadowBlur = particle.size * 2 * blink
      context.beginPath()
      context.ellipse(particle.x, particle.y + particle.size * 0.3, particle.size * 0.6, particle.size, 0, 0, TAU)
      context.fill()
      context.shadowBlur = 0
      context.fillStyle = '#5a5a6a'
      context.fillRect(particle.x - particle.size * 0.35, particle.y - particle.size * 0.95, particle.size * 0.7, particle.size * 0.45)
      context.strokeStyle = '#1a1530'
      context.lineWidth = clayLine(radius) * 0.35
      context.stroke()
      context.restore()
    },
  },
  [CompanionTrail.Aurora]: {
    rate: 10,
    spawn: (blob, back, center, direction) => ({ x: back, y: center + randomBetween(-0.4, 0.4) * blob.radius, vx: -direction * randomBetween(5, 15), vy: -randomBetween(15, 35), life: randomBetween(1.2, 1.8), size: blob.radius * randomBetween(0.35, 0.55), color: pick(['120, 255, 190', '140, 120, 255', '90, 220, 255']) }),
    draw: (context, particle, life) => {
      context.save()
      const gradient = context.createRadialGradient(particle.x, particle.y, 0, particle.x, particle.y, particle.size)
      gradient.addColorStop(0, `rgba(${particle.color}, ${0.6 * fade(life)})`)
      gradient.addColorStop(1, `rgba(${particle.color}, 0)`)
      context.fillStyle = gradient
      context.beginPath()
      context.ellipse(particle.x, particle.y, particle.size * 0.6, particle.size * 1.2, Math.sin(particle.seed) * 0.4, 0, TAU)
      context.fill()
      context.restore()
    },
  },
  [CompanionTrail.CandyCanes]: {
    rate: 3.5,
    spawn: (blob, back, center, direction) => ({ x: back, y: center - blob.radius * 0.2, vx: -direction * randomBetween(20, 40), vy: -randomBetween(40, 80), gravity: 160, life: 1.2, size: blob.radius * 0.6, spin: randomBetween(-5, 5) }),
    draw: (context, particle, life, radius) => drawCandyCane(context, particle.x, particle.y, particle.size, particle.rotation, fade(life, 2), clayLine(radius) * 0.5),
  },
  [CompanionTrail.GiftRibbons]: {
    rate: 4,
    spawn: (blob, back, center, direction) => ({ x: back, y: center + randomBetween(-0.3, 0.3) * blob.radius, vx: -direction * randomBetween(10, 25), vy: randomBetween(-30, -10), gravity: 25, life: randomBetween(1.3, 1.8), size: blob.radius * randomBetween(0.3, 0.45), spin: randomBetween(-2, 2), color: pick(RIBBONS) }),
    draw: (context, particle, life, radius) => {
      context.save()
      context.globalAlpha = fade(life)
      context.translate(particle.x, particle.y)
      context.rotate(particle.rotation)
      context.lineCap = 'round'
      ;[
        ['#1a1530', particle.size * 0.22 + clayLine(radius) * 0.4],
        [particle.color, particle.size * 0.22],
      ].forEach(([color, width]) => {
        context.strokeStyle = String(color)
        context.lineWidth = Number(width)
        context.beginPath()
        for (let step = 0; step <= 16; step++) {
          const progress = step / 16
          const angle = progress * TAU * 1.5 + particle.life * 4
          const x = (progress - 0.5) * particle.size * 2
          const y = Math.sin(angle) * particle.size * 0.4
          if (step === 0) {
            context.moveTo(x, y)
          } else {
            context.lineTo(x, y)
          }
        }
        context.stroke()
      })
      context.restore()
    },
  },
}
