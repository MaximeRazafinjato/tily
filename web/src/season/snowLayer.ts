import { shouldRender } from '../ambiance/renderPacing'
import { SnowIntensity } from '../bridge/seasonMessages'
import { useAppearanceStore } from '../store/appearanceStore'

const SURFACE_SELECTOR = '[data-snow], footer[data-perch]'
const BIN_PX = 3
const MAX_DEPTH = 6
const SHED_EVERY = 6
const REFRESH_MS = 400
const SETTLE_MS = 1000
const SWEEP_RADIUS = 16
const SWEEP_REACH = 12
const SWEEP_PUFFS = 3
const MAX_PIXEL_RATIO = 1.5
const MAX_STEP_S = 0.05
const DEFAULT_FPS = 30
const SETTLE_PER_S = 0.012
const SNOW_FILL = '#f4f8ff'
const RATES: Record<SnowIntensity, number> = {
  [SnowIntensity.Off]: 0,
  [SnowIntensity.VeryLight]: 3,
  [SnowIntensity.Flakes]: 8,
  [SnowIntensity.Normal]: 18,
}
const CRYSTAL_ARMS = Array.from({ length: 6 }, (_, arm) => {
  const angle = (arm * Math.PI) / 3
  return { x: Math.cos(angle), y: Math.sin(angle), leftX: Math.cos(angle - 0.9) * 0.35, leftY: Math.sin(angle - 0.9) * 0.35, rightX: Math.cos(angle + 0.9) * 0.35, rightY: Math.sin(angle + 0.9) * 0.35 }
})

interface Surface {
  element: Element
  left: number
  top: number
  width: number
  depths: Float32Array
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

const newSurface = (element: Element, rect: DOMRect): Surface => ({ element, left: rect.left, top: rect.top, width: rect.width, depths: new Float32Array(Math.max(2, Math.ceil(rect.width / BIN_PX))) })

const heightAt = (depths: Float32Array, index: number): number => (depths[Math.max(0, index - 1)] + depths[index] * 2 + depths[Math.min(depths.length - 1, index + 1)]) / 4

const traceCrystal = (context: CanvasPath, flake: Flake): void => {
  const cos = Math.cos(flake.rotation) * flake.size
  const sin = Math.sin(flake.rotation) * flake.size
  const line = (fromX: number, fromY: number, toX: number, toY: number) => {
    context.moveTo(flake.x + fromX * cos - fromY * sin, flake.y + fromX * sin + fromY * cos)
    context.lineTo(flake.x + toX * cos - toY * sin, flake.y + toX * sin + toY * cos)
  }
  for (const arm of CRYSTAL_ARMS) {
    const midX = arm.x * 0.55
    const midY = arm.y * 0.55
    line(0, 0, arm.x, arm.y)
    line(midX, midY, midX + arm.leftX, midY + arm.leftY)
    line(midX, midY, midX + arm.rightX, midY + arm.rightY)
  }
}

const paintDrift = (context: CanvasRenderingContext2D, surface: Surface): void => {
  const { depths, left, top } = surface
  let deepest = 0
  for (let index = 0; index < depths.length; index++) {
    deepest = Math.max(deepest, depths[index])
  }
  if (deepest < 0.4) {
    return
  }
  const xAt = (index: number) => left + index * BIN_PX + BIN_PX / 2
  context.beginPath()
  context.moveTo(left, top)
  for (let index = 0; index < depths.length; index++) {
    context.lineTo(xAt(index), top - heightAt(depths, index))
  }
  context.lineTo(left + depths.length * BIN_PX, top)
  context.closePath()
  context.fillStyle = SNOW_FILL
  context.fill()
  context.beginPath()
  for (let index = 0; index < depths.length; index++) {
    if (index === 0) {
      context.moveTo(xAt(index), top - heightAt(depths, index))
    } else {
      context.lineTo(xAt(index), top - heightAt(depths, index))
    }
  }
  context.strokeStyle = `rgba(26, 21, 48, ${Math.min(0.5, deepest / MAX_DEPTH)})`
  context.lineWidth = 1.1
  context.stroke()
}

export const startSnowLayer = (canvas: HTMLCanvasElement, intensity: () => SnowIntensity): (() => void) => {
  const context = canvas.getContext('2d')
  const drifts = document.createElement('canvas')
  const driftContext = drifts.getContext('2d')
  if (!context || !driftContext) {
    return () => {}
  }
  let surfaces: Surface[] = []
  const flakes: Flake[] = []
  const puffs: Puff[] = []
  let width = 0
  let height = 0
  let ratio = 1
  let driftsDirty = true
  let shown = true
  const fit = () => {
    ratio = Math.min(devicePixelRatio, MAX_PIXEL_RATIO)
    width = innerWidth
    height = innerHeight
    ;[canvas, drifts].forEach((target) => {
      target.width = Math.round(width * ratio)
      target.height = Math.round(height * ratio)
    })
    context.setTransform(ratio, 0, 0, ratio, 0, 0)
    driftContext.setTransform(ratio, 0, 0, ratio, 0, 0)
    driftsDirty = true
  }
  const fall = (x: number, y: number, size: number, vx: number) => puffs.push({ x, y, vx, vy: -20 - Math.random() * 30, life: 1, size })
  const shed = (surface: Surface) => {
    surface.depths.forEach((depth, index) => {
      if (depth > 1.5 && index % SHED_EVERY === 0 && Math.random() < 0.5) {
        fall(surface.left + index * BIN_PX, surface.top - depth, 1.2 + depth * 0.35, (Math.random() - 0.5) * 40)
      }
    })
    driftsDirty = true
  }
  const readSurfaces = () => {
    const next: Surface[] = []
    document.querySelectorAll(SURFACE_SELECTOR).forEach((element) => {
      const rect = visibleRect(element)
      if (!rect) {
        return
      }
      const previous = surfaces.find((surface) => surface.element === element)
      if (previous && Math.abs(previous.left - rect.left) < 1 && Math.abs(previous.top - rect.top) < 1 && Math.abs(previous.width - rect.width) < 1) {
        next.push(previous)
        return
      }
      if (previous) {
        shed(previous)
      }
      next.push(newSurface(element, rect))
    })
    surfaces.filter((surface) => !next.includes(surface)).forEach(shed)
    surfaces = next
  }
  const sweep = (event: PointerEvent) => {
    surfaces.forEach((surface) => {
      if (event.clientY < surface.top - SWEEP_REACH || event.clientY > surface.top + 6 || event.clientX < surface.left - SWEEP_RADIUS || event.clientX > surface.left + surface.width + SWEEP_RADIUS) {
        return
      }
      const from = Math.max(0, Math.floor((event.clientX - SWEEP_RADIUS - surface.left) / BIN_PX))
      const to = Math.min(surface.depths.length - 1, Math.ceil((event.clientX + SWEEP_RADIUS - surface.left) / BIN_PX))
      let removed = 0
      for (let index = from; index <= to; index++) {
        removed += surface.depths[index]
        surface.depths[index] = 0
      }
      if (removed > 0.8) {
        for (let puff = 0; puff < SWEEP_PUFFS; puff++) {
          fall(event.clientX + (Math.random() - 0.5) * SWEEP_RADIUS, surface.top - 2, 1.2 + Math.random(), (Math.random() - 0.5) * 60)
        }
        driftsDirty = true
      }
    })
  }
  const land = (flake: Flake): boolean => {
    const surface = surfaces.find((candidate) => flake.x >= candidate.left && flake.x < candidate.left + candidate.width && flake.y >= candidate.top - MAX_DEPTH && flake.y <= candidate.top + 2)
    if (!surface) {
      return false
    }
    const index = Math.floor((flake.x - surface.left) / BIN_PX)
    const amount = flake.crystal ? 0.9 : 0.45
    for (let offset = -1; offset <= 1; offset++) {
      const target = index + offset
      if (target >= 0 && target < surface.depths.length) {
        surface.depths[target] = Math.min(MAX_DEPTH, surface.depths[target] + amount * (offset === 0 ? 1 : 0.45))
      }
    }
    driftsDirty = true
    return true
  }
  const settle = (elapsed: number) => {
    surfaces.forEach((surface) => {
      for (let index = 0; index < surface.depths.length; index++) {
        if (surface.depths[index] > 0) {
          surface.depths[index] = Math.max(0, surface.depths[index] - SETTLE_PER_S * elapsed)
          driftsDirty = true
        }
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
  let settleAt = previous
  let spawn = 0
  const tick = (now: number) => {
    frame = requestAnimationFrame(tick)
    const performanceSettings = useAppearanceStore.getState().ambiance?.performance
    const fps = performanceSettings?.fpsLimit ?? DEFAULT_FPS
    if (document.hidden || now - previous < 1000 / fps - 2 || (performanceSettings && !shouldRender(performanceSettings, now, previous))) {
      return
    }
    const dt = Math.min(MAX_STEP_S, (now - previous) / 1000)
    previous = now
    if (now - readAt > REFRESH_MS) {
      readAt = now
      readSurfaces()
    }
    if (now - settleAt > SETTLE_MS) {
      settle((now - settleAt) / 1000)
      settleAt = now
    }
    spawn += RATES[intensity()] * dt * (width / 1400)
    while (spawn >= 1) {
      spawn -= 1
      const crystal = Math.random() < 0.18
      flakes.push({ x: Math.random() * width, y: -8, vy: 22 + Math.random() * 36, sway: 8 + Math.random() * 18, phase: Math.random() * 6, size: crystal ? 3 + Math.random() * 2.5 : 1 + Math.random() * 1.8, crystal, rotation: Math.random() * 6 })
    }
    const moving = flakes.length > 0 || puffs.length > 0
    if (!moving && !driftsDirty && !shown) {
      return
    }
    if (driftsDirty) {
      driftContext.clearRect(0, 0, width, height)
      surfaces.forEach((surface) => paintDrift(driftContext, surface))
      driftsDirty = false
    }
    context.clearRect(0, 0, width, height)
    context.drawImage(drifts, 0, 0, width, height)
    shown = moving
    for (let index = flakes.length - 1; index >= 0; index--) {
      const flake = flakes[index]
      flake.y += flake.vy * dt
      flake.phase += dt
      flake.x += Math.sin(flake.phase * 1.3) * flake.sway * dt
      flake.rotation += dt * 0.8
      if (land(flake) || flake.y > height + 10) {
        flakes.splice(index, 1)
      }
    }
    context.fillStyle = '#ffffff'
    context.globalAlpha = 0.8
    context.beginPath()
    flakes.forEach((flake) => {
      if (!flake.crystal) {
        context.moveTo(flake.x + flake.size, flake.y)
        context.arc(flake.x, flake.y, flake.size, 0, Math.PI * 2)
      }
    })
    context.fill()
    context.strokeStyle = 'rgba(255, 255, 255, 0.95)'
    context.lineWidth = 1.1
    context.lineCap = 'round'
    context.globalAlpha = 0.95
    context.beginPath()
    flakes.forEach((flake) => {
      if (flake.crystal) {
        traceCrystal(context, flake)
      }
    })
    context.stroke()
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
    canvas.width = 0
    drifts.width = 0
  }
}
