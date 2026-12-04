import { drawClayParts, star } from '../../companions/cosmetics/clayShapes'
import { giftParts } from '../../season/sleighDrawing'
import { drawBlobSleigh } from '../../companions/winter/blobSleigh'
import { ALERT_MS, animateCanvas, easedFrames, pick, randomBetween, removeWhenDone, shadesOf, spawnOverlay } from './alertKit'

const GIFT_RAIN_MS = 2800
const SLEIGH_MS = 2600
const WRAP_MS = 2400
const BELLS_MS = 2200
const FLURRY_MS = 2200
const GIFT_COLORS = ['#5ab4ff', '#3fae5a', '#c77dff', '#ffd84a', '#ff8a3a']
const PAPER_COLORS = ['#e0404a', '#3fae5a', '#5ab4ff', '#ffd84a', '#ffffff']
const STATUS_BAR_PX = 24
const GOLD = '#ffd84a'
const INK = '#1a1530'

const giftSprites = new Map<string, HTMLCanvasElement>()

const giftSprite = (tint: string, size: number): HTMLCanvasElement => {
  const rounded = Math.round(size)
  const key = `${tint}:${rounded}`
  const cached = giftSprites.get(key)
  if (cached) {
    return cached
  }
  const sprite = document.createElement('canvas')
  sprite.width = rounded * 3
  sprite.height = rounded * 3
  const context = sprite.getContext('2d')
  if (context) {
    context.translate(sprite.width / 2, sprite.height / 2)
    drawClayParts(context, giftParts(0, tint), 0, rounded)
  }
  giftSprites.set(key, sprite)
  return sprite
}

export const playGiftRain = (color: string): void =>
  animateCanvas(GIFT_RAIN_MS, (context, width, height) => {
    const floor = height - STATUS_BAR_PX
    const gifts = Array.from({ length: 18 }, () => ({
      x: randomBetween(0.05, 0.95) * width,
      y: -randomBetween(20, height * 0.8),
      vy: randomBetween(2, 5),
      spin: randomBetween(-0.08, 0.08),
      angle: randomBetween(-0.5, 0.5),
      size: Math.round(randomBetween(11, 18)),
      tint: pick([...GIFT_COLORS, color]),
      bounces: 0,
    }))
    return (_progress, step, fade) => {
      context.clearRect(0, 0, width, height)
      context.globalAlpha = fade
      gifts.forEach((gift) => {
        gift.vy += 0.35 * step
        gift.y += gift.vy * step
        gift.angle += gift.spin * step
        if (gift.y > floor - gift.size && gift.vy > 0) {
          gift.y = floor - gift.size
          gift.vy = gift.bounces < 2 ? -gift.vy * 0.45 : 0
          gift.spin *= 0.5
          gift.bounces++
        }
        const sprite = giftSprite(gift.tint, gift.size)
        context.save()
        context.translate(gift.x, gift.y)
        context.rotate(gift.angle)
        context.drawImage(sprite, -sprite.width / 2, -sprite.height / 2)
        context.restore()
      })
    }
  })

export const playSleighPass = (): void =>
  animateCanvas(SLEIGH_MS, (context, width, height) => {
    const sparkles: { x: number; y: number; life: number }[] = []
    return (progress, step, fade) => {
      context.clearRect(0, 0, width, height)
      const size = Math.min(width, height) * 0.06
      const x = -size * 8 + progress * (width + size * 12)
      const y = height * (0.7 - progress * 0.45) + Math.sin(progress * Math.PI * 5) * size * 0.4
      for (let index = 0; index < 4 * step; index++) {
        sparkles.push({ x: x - size * 1.6 + randomBetween(-8, 8), y: y + randomBetween(-size * 0.4, size * 0.6), life: 1 })
      }
      for (let index = sparkles.length - 1; index >= 0; index--) {
        const sparkle = sparkles[index]
        sparkle.life -= 0.02 * step
        sparkle.y += 0.4 * step
        if (sparkle.life <= 0) {
          sparkles.splice(index, 1)
          continue
        }
        context.globalAlpha = sparkle.life * fade
        drawClayParts(context, [{ points: star(sparkle.x, sparkle.y, 4 + sparkle.life * 4, 0.4), fill: GOLD, noLine: true }], 0, 1)
      }
      context.globalAlpha = fade
      drawBlobSleigh(context, x, y, size, progress * 8)
    }
  })

export const playWrappingPaper = (color: string): void =>
  animateCanvas(WRAP_MS, (context, width, height) => {
    const colors = [...PAPER_COLORS, ...shadesOf(color)]
    const pieces = Array.from({ length: 70 }, () => {
      const angle = randomBetween(0, Math.PI * 2)
      const speed = randomBetween(6, 20)
      return { x: width / 2, y: height / 2, vx: Math.cos(angle) * speed, vy: Math.sin(angle) * speed - 4, angle: randomBetween(0, 6), spin: randomBetween(-0.3, 0.3), width: randomBetween(14, 30), height: randomBetween(10, 22), fill: pick(colors), stripe: pick(colors) }
    })
    const ribbons = Array.from({ length: 14 }, () => ({ x: width / 2, y: height / 2, vx: randomBetween(-12, 12), vy: randomBetween(-16, -4), phase: randomBetween(0, 6), fill: pick(colors) }))
    return (progress, step, fade) => {
      context.clearRect(0, 0, width, height)
      context.globalAlpha = fade
      pieces.forEach((piece) => {
        piece.vx *= 0.97 ** step
        piece.vy = piece.vy * 0.97 ** step + 0.35 * step
        piece.x += piece.vx * step
        piece.y += piece.vy * step
        piece.angle += piece.spin * step
        context.save()
        context.translate(piece.x, piece.y)
        context.rotate(piece.angle)
        context.scale(1, Math.cos(piece.angle * 3))
        context.fillStyle = piece.fill
        context.strokeStyle = INK
        context.lineWidth = 1.5
        context.fillRect(-piece.width / 2, -piece.height / 2, piece.width, piece.height)
        context.strokeRect(-piece.width / 2, -piece.height / 2, piece.width, piece.height)
        context.fillStyle = piece.stripe
        context.fillRect(-piece.width / 2, -piece.height * 0.12, piece.width, piece.height * 0.24)
        context.restore()
      })
      context.lineCap = 'round'
      ribbons.forEach((ribbon) => {
        ribbon.vy += 0.3 * step
        ribbon.x += ribbon.vx * step
        ribbon.y += ribbon.vy * step
        context.strokeStyle = ribbon.fill
        context.lineWidth = 5
        context.beginPath()
        for (let segment = 0; segment < 12; segment++) {
          const px = ribbon.x - ribbon.vx * segment * 0.8 + Math.sin(segment * 0.9 + ribbon.phase + progress * 20) * 8
          const py = ribbon.y - ribbon.vy * segment * 0.8
          if (segment === 0) {
            context.moveTo(px, py)
          } else {
            context.lineTo(px, py)
          }
        }
        context.stroke()
      })
    }
  })

export const playHoHoHo = (color: string): void => {
  const band = spawnOverlay('div', {
    position: 'absolute',
    inset: '0',
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'center',
    gap: '0.4em',
    font: '900 72px var(--font-sans)',
    color: '#ffffff',
  })
  ;['HO', 'HO', 'HO'].forEach((word, index) => {
    const span = document.createElement('span')
    span.textContent = word
    Object.assign(span.style, { WebkitTextStroke: `4px ${INK}`, paintOrder: 'stroke fill', textShadow: `0 6px 0 ${INK}, 0 0 30px ${color}`, color: index === 1 ? '#e0404a' : '#ffffff' })
    band.append(span)
    span.animate(
      easedFrames([
        { transform: 'translateY(60px) scale(0.3) rotate(-12deg)', opacity: 0 },
        { transform: 'translateY(-12px) scale(1.15) rotate(6deg)', opacity: 1, offset: 0.18 + index * 0.08 },
        { transform: 'translateY(0) scale(1) rotate(0deg)', opacity: 1, offset: 0.75 },
        { transform: 'translateY(-40px) scale(0.9)', opacity: 0 },
      ]),
      { duration: ALERT_MS },
    )
  })
  removeWhenDone(band, band.animate([{ opacity: 1 }, { opacity: 1 }], { duration: ALERT_MS }))
}

const bellSvg = (color: string): string =>
  `<svg viewBox="0 0 64 64" width="64" height="64"><path d="M32 8c-11 0-18 9-18 20v12l-6 8h48l-6-8V28C50 17 43 8 32 8z" fill="${GOLD}" stroke="${INK}" stroke-width="3.5" stroke-linejoin="round"/><path d="M20 40h24" stroke="#c99a20" stroke-width="3"/><circle cx="32" cy="52" r="5" fill="#c99a20" stroke="${INK}" stroke-width="3"/><path d="M24 6c4 3 12 3 16 0" stroke="${color}" stroke-width="5" stroke-linecap="round" fill="none"/></svg>`

export const playBells = (color: string): void => {
  const corners: Partial<CSSStyleDeclaration>[] = [
    { left: '18px', top: '40px' },
    { right: '18px', top: '40px' },
    { left: '18px', bottom: '36px' },
    { right: '18px', bottom: '36px' },
  ]
  corners.forEach((corner, index) => {
    const bell = spawnOverlay('div', { position: 'absolute', width: '64px', height: '64px', transformOrigin: '50% 10%', ...corner })
    bell.innerHTML = bellSvg(color)
    const swing = index % 2 ? -1 : 1
    removeWhenDone(
      bell,
      bell.animate(
        [
          { transform: 'scale(0) rotate(0deg)', opacity: 0 },
          { transform: `scale(1) rotate(${24 * swing}deg)`, opacity: 1, offset: 0.12 },
          { transform: `rotate(${-22 * swing}deg)`, offset: 0.3 },
          { transform: `rotate(${18 * swing}deg)`, offset: 0.48 },
          { transform: `rotate(${-12 * swing}deg)`, offset: 0.66 },
          { transform: 'rotate(0deg)', opacity: 1, offset: 0.85 },
          { transform: 'scale(0.4)', opacity: 0 },
        ],
        { duration: BELLS_MS, easing: 'ease-in-out' },
      ),
    )
  })
}

export const playSnowFlurry = (): void =>
  animateCanvas(FLURRY_MS, (context, width, height) => {
    const pane = document.querySelector('[data-pane-id][data-active="true"]') ?? document.querySelector('[data-pane-id]')
    const bounds = pane?.getBoundingClientRect() ?? new DOMRect(width * 0.25, height * 0.25, width * 0.5, height * 0.5)
    const centerX = bounds.left + bounds.width / 2
    const centerY = bounds.top + bounds.height / 2
    const flakes = Array.from({ length: 180 }, () => ({ angle: randomBetween(0, Math.PI * 2), radius: randomBetween(0.3, 1.2), speed: randomBetween(0.02, 0.05), size: randomBetween(1.5, 4.5) }))
    return (progress, step, fade) => {
      context.clearRect(0, 0, width, height)
      context.fillStyle = '#ffffff'
      flakes.forEach((flake) => {
        flake.angle += flake.speed * step
        const spread = 0.5 + progress * 0.6
        const x = centerX + Math.cos(flake.angle) * (bounds.width / 2) * flake.radius * spread
        const y = centerY + Math.sin(flake.angle) * (bounds.height / 2) * flake.radius * spread + progress * 40
        context.globalAlpha = fade * (0.6 + 0.4 * Math.sin(flake.angle * 3))
        context.beginPath()
        context.arc(x, y, flake.size, 0, Math.PI * 2)
        context.fill()
      })
    }
  })

export const playJingle = (): void => {
  const AudioContextClass = window.AudioContext
  if (!AudioContextClass) {
    return
  }
  const audio = new AudioContextClass()
  const notes = [1318.5, 1568, 1318.5, 1568, 2093]
  notes.forEach((frequency, index) => {
    const start = audio.currentTime + index * 0.09
    for (const partial of [1, 2.76, 5.4]) {
      const oscillator = audio.createOscillator()
      const gain = audio.createGain()
      oscillator.type = 'sine'
      oscillator.frequency.value = frequency * partial
      gain.gain.setValueAtTime(0.0001, start)
      gain.gain.exponentialRampToValueAtTime(0.09 / partial, start + 0.01)
      gain.gain.exponentialRampToValueAtTime(0.0001, start + 0.6)
      oscillator.connect(gain).connect(audio.destination)
      oscillator.start(start)
      oscillator.stop(start + 0.65)
    }
  })
  setTimeout(() => void audio.close(), 1500)
}
