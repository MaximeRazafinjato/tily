const SPRITE_PX = 64
const MAX_GRADIENTS = 96

const sprites = new Map<string, HTMLCanvasElement>()
const gradients = new WeakMap<CanvasRenderingContext2D, Map<string, CanvasGradient>>()

export const glowSprite = (rgb: string): HTMLCanvasElement => {
  const cached = sprites.get(rgb)
  if (cached) {
    return cached
  }
  const sprite = document.createElement('canvas')
  sprite.width = SPRITE_PX
  sprite.height = SPRITE_PX
  const context = sprite.getContext('2d')
  if (context) {
    const half = SPRITE_PX / 2
    const gradient = context.createRadialGradient(half, half, 0, half, half, half)
    gradient.addColorStop(0, `rgba(${rgb}, 1)`)
    gradient.addColorStop(1, `rgba(${rgb}, 0)`)
    context.fillStyle = gradient
    context.fillRect(0, 0, SPRITE_PX, SPRITE_PX)
  }
  sprites.set(rgb, sprite)
  return sprite
}

export const drawGlow = (context: CanvasRenderingContext2D, rgb: string, x: number, y: number, radiusX: number, radiusY: number, rotation: number, alpha: number): void => {
  if (alpha <= 0 || radiusX <= 0 || radiusY <= 0) {
    return
  }
  context.save()
  context.globalAlpha *= alpha
  context.translate(x, y)
  if (rotation) {
    context.rotate(rotation)
  }
  context.drawImage(glowSprite(rgb), -radiusX, -radiusY, radiusX * 2, radiusY * 2)
  context.restore()
}

export const cachedGradient = (context: CanvasRenderingContext2D, key: string, radius: number, build: () => CanvasGradient): CanvasGradient => {
  let cache = gradients.get(context)
  if (!cache) {
    cache = new Map()
    gradients.set(context, cache)
  }
  const id = `${key}|${Math.round(radius)}`
  const found = cache.get(id)
  if (found) {
    return found
  }
  if (cache.size >= MAX_GRADIENTS) {
    cache.clear()
  }
  const gradient = build()
  cache.set(id, gradient)
  return gradient
}
