import { shouldRender } from '../ambiance/renderPacing'
import { SnowIntensity } from '../bridge/seasonMessages'
import { useAppearanceStore } from '../store/appearanceStore'

const SURFACE_SELECTOR = '[data-snow], footer[data-perch]'
const BIN_PX = 3
const MAX_DEPTH = 6
const REFRESH_MS = 400
const SWEEP_RADIUS = 16
const SWEEP_REACH = 12
const MAX_PIXEL_RATIO = 1.5
const MAX_STEP_S = 0.05
const SETTLE_PER_S = 0.012
const RATES: Record<SnowIntensity, number> = {
  [SnowIntensity.Off]: 0,
  [SnowIntensity.Flakes]: 14,
  [SnowIntensity.Normal]: 38,
  [SnowIntensity.Storm]: 110,
}

interface Surface {
  element: Element
  left: number
  top: number
  width: number
  bins: Float32Array
}

interface Flake {
  x: number
  y: number
  vy: number
  sway: number
  phase: number
  size: number
  crystal: boolean
  rotation: number
}

interface Puff {
  x: number
  y: number
  vx: number
  vy: number
  life: number
  size: number
}

const visibleRect = (element: Element): DOMRect | null => {
  if (element.getClientRects().length === 0) {
    return null
  }
  const rect = element.getBoundingClientRect()
  return rect.width > 20 && rect.top >= 0 && rect.top < innerHeight ? rect : null
}

const drawCrystal = (context: CanvasRenderingContext2D, flake: Flake): void => {
  context.save()
  context.translate(flake.x, flake.y)
  context.rotate(flake.rotation)
  context.beginPath()
  for (let arm = 0; arm < 6; arm++) {
    const angle = (arm * Math.PI) / 3
    const tipX = Math.cos(angle) * flake.size
    const tipY = Math.sin(angle) * flake.size
    context.moveTo(0, 0)
    context.lineTo(tipX, tipY)
    for (const side of [-1, 1]) {
      context.moveTo(tipX * 0.55, tipY * 0.55)
      context.lineTo(tipX * 0.55 + Math.cos(angle + side * 0.9) * flake.size * 0.35, tipY * 0.55 + Math.sin(angle + side * 0.9) * flake.size * 0.35)
    }
  }
  context.stroke()
  context.restore()
}

const drawDrift = (context: CanvasRenderingContext2D, surface: Surface): void => {
  const { bins, left, top } = surface
  if (!bins.some((depth) => depth > 0.4)) {
    return
  }
  const heights = Array.from(bins, (_, index) => {
    const before = bins[Math.max(0, index - 1)]
    const after = bins[Math.min(bins.length - 1, index + 1)]
    return (before + bins[index] * 2 + after) / 4
  })
  context.beginPath()
  context.moveTo(left, top)
  heights.forEach((depth, index) => context.lineTo(left + index * BIN_PX + BIN_PX / 2, top - depth))
  context.lineTo(left + heights.length * BIN_PX, top)
  context.closePath()
  const gradient = context.createLinearGradient(0, top - MAX_DEPTH, 0, top)
  gradient.addColorStop(0, '#ffffff')
  gradient.addColorStop(0.7, '#eef4fd')
  gradient.addColorStop(1, '#c8d8f0')
  context.fillStyle = gradient
  context.fill()
  context.beginPath()
  heights.forEach((depth, index) => {
    const x = left + index * BIN_PX + BIN_PX / 2
    if (index === 0) {
      context.moveTo(x, top - depth)
    } else {
      context.lineTo(x, top - depth)
    }
  })
  context.strokeStyle = depthStroke(heights)
  context.lineWidth = 1.1
  context.stroke()
}

const depthStroke = (heights: number[]): string => `rgba(26, 21, 48, ${Math.min(0.5, Math.max(...heights) / MAX_DEPTH)})`

export const startSnowLayer = (canvas: HTMLCanvasElement, intensity: () => SnowIntensity): (() => void) => {
  const context = canvas.getContext('2d')
  if (!context) {
    return () => {}
  }
  let surfaces: Surface[] = []
  const flakes: Flake[] = []
  const puffs: Puff[] = []
  let width = 0
  let height = 0
  const fit = () => {
    const ratio = Math.min(devicePixelRatio, MAX_PIXEL_RATIO)
    width = innerWidth
    height = innerHeight
    canvas.width = Math.round(width * ratio)
    canvas.height = Math.round(height * ratio)
    context.setTransform(ratio, 0, 0, ratio, 0, 0)
  }
  const shed = (surface: Surface) => {
    surface.bins.forEach((depth, index) => {
      if (depth > 1.5 && Math.random() < 0.5) {
        puffs.push({ x: surface.left + index * BIN_PX, y: surface.top - depth, vx: (Math.random() - 0.5) * 40, vy: -20 - Math.random() * 30, life: 1, size: 1.2 + depth * 0.35 })
      }
    })
  }
  const readSurfaces = () => {
    const next: Surface[] = []
    document.querySelectorAll(SURFACE_SELECTOR).forEach((element) => {
      const rect = visibleRect(element)
      if (!rect) {
        return
      }
      const previous = surfaces.find((surface) => surface.element === element)
      const bins = Math.ceil(rect.width / BIN_PX)
      if (previous && Math.abs(previous.left - rect.left) < 1 && Math.abs(previous.top - rect.top) < 1 && previous.bins.length === bins) {
        next.push(previous)
        return
      }
      if (previous) {
        shed(previous)
      }
      next.push({ element, left: rect.left, top: rect.top, width: rect.width, bins: new Float32Array(bins) })
    })
    surfaces.filter((surface) => !next.includes(surface)).forEach(shed)
    surfaces = next
  }
  const sweep = (event: PointerEvent) => {
    surfaces.forEach((surface) => {
      if (event.clientY < surface.top - SWEEP_REACH || event.clientY > surface.top + 6 || event.clientX < surface.left - SWEEP_RADIUS || event.clientX > surface.left + surface.width + SWEEP_RADIUS) {
        return
      }
      const center = Math.round((event.clientX - surface.left) / BIN_PX)
      const reach = Math.round(SWEEP_RADIUS / BIN_PX)
      for (let index = Math.max(0, center - reach); index < Math.min(surface.bins.length, center + reach); index++) {
        if (surface.bins[index] > 0.8) {
          puffs.push({ x: surface.left + index * BIN_PX, y: surface.top - surface.bins[index], vx: Math.sign(event.movementX || 1) * (40 + Math.random() * 80), vy: -40 - Math.random() * 60, life: 1, size: 1 + surface.bins[index] * 0.3 })
        }
        surface.bins[index] = 0
      }
    })
  }
  fit()
  readSurfaces()
  addEventListener('resize', fit)
  document.addEventListener('pointermove', sweep, { passive: true })
  let frame = 0
  let previous = performance.now()
  let readAt = previous
  let spawn = 0
  const tick = (now: number) => {
    frame = requestAnimationFrame(tick)
    const performanceSettings = useAppearanceStore.getState().ambiance?.performance
    if (document.hidden || (performanceSettings && !shouldRender(performanceSettings, now, previous))) {
      return
    }
    const dt = Math.min(MAX_STEP_S, (now - previous) / 1000)
    previous = now
    if (now - readAt > REFRESH_MS) {
      readAt = now
      readSurfaces()
    }
    spawn += RATES[intensity()] * dt * (width / 1400)
    while (spawn >= 1) {
      spawn -= 1
      const crystal = Math.random() < 0.18
      flakes.push({ x: Math.random() * width, y: -8, vy: 22 + Math.random() * 36, sway: 8 + Math.random() * 18, phase: Math.random() * 6, size: crystal ? 3 + Math.random() * 2.5 : 1 + Math.random() * 1.8, crystal, rotation: Math.random() * 6 })
    }
    context.clearRect(0, 0, width, height)
    surfaces.forEach((surface) => {
      for (let index = 0; index < surface.bins.length; index++) {
        surface.bins[index] = Math.max(0, surface.bins[index] - SETTLE_PER_S * dt)
      }
      drawDrift(context, surface)
    })
    context.fillStyle = '#ffffff'
    context.strokeStyle = 'rgba(255, 255, 255, 0.95)'
    context.lineWidth = 1.1
    context.lineCap = 'round'
    for (let index = flakes.length - 1; index >= 0; index--) {
      const flake = flakes[index]
      const previousY = flake.y
      flake.y += flake.vy * dt
      flake.phase += dt
      flake.x += Math.sin(flake.phase * 1.3) * flake.sway * dt
      flake.rotation += dt * 0.8
      const landing = surfaces.find((surface) => {
        if (flake.x < surface.left || flake.x >= surface.left + surface.width) {
          return false
        }
        const depth = surface.bins[Math.floor((flake.x - surface.left) / BIN_PX)] ?? 0
        return previousY <= surface.top - depth && flake.y >= surface.top - depth
      })
      if (landing) {
        const bin = Math.floor((flake.x - landing.left) / BIN_PX)
        const amount = flake.crystal ? 0.9 : 0.45
        for (let offset = -1; offset <= 1; offset++) {
          const target = bin + offset
          if (target >= 0 && target < landing.bins.length) {
            landing.bins[target] = Math.min(MAX_DEPTH, landing.bins[target] + amount * (offset === 0 ? 1 : 0.45))
          }
        }
        flakes.splice(index, 1)
        continue
      }
      if (flake.y > height + 10) {
        flakes.splice(index, 1)
        continue
      }
      context.globalAlpha = flake.crystal ? 0.95 : 0.8
      if (flake.crystal) {
        drawCrystal(context, flake)
      } else {
        context.beginPath()
        context.arc(flake.x, flake.y, flake.size, 0, Math.PI * 2)
        context.fill()
      }
    }
    for (let index = puffs.length - 1; index >= 0; index--) {
      const puff = puffs[index]
      puff.life -= dt * 1.4
      puff.vy += 220 * dt
      puff.x += puff.vx * dt
      puff.y += puff.vy * dt
      if (puff.life <= 0) {
        puffs.splice(index, 1)
        continue
      }
      context.globalAlpha = puff.life
      context.beginPath()
      context.arc(puff.x, puff.y, puff.size, 0, Math.PI * 2)
      context.fill()
    }
    context.globalAlpha = 1
  }
  frame = requestAnimationFrame(tick)
  return () => {
    cancelAnimationFrame(frame)
    removeEventListener('resize', fit)
    document.removeEventListener('pointermove', sweep)
  }
}
