import { useEffect, useRef } from 'react'
import { drawClayParts, densify, ring, roundedBox, star } from '../companions/cosmetics/clayShapes'
import { startCosmeticPreview } from '../companions/wardrobePreview'
import { giftOpeningDone } from '../season/seasonActions'
import { useSeasonStore, type GiftOpening as Opening } from '../store/seasonStore'

const WIDTH = 220
const HEIGHT = 260
const SCALE = 13
const SHAKE_S = 0.55
const POP_S = 0.35
const DURATION_S = 3.6
const MAX_PIXEL_RATIO = 2
const LAYER_Z_INDEX = 17
const PAPER = '#5ab4ff'
const RIBBON = '#e0404a'
const GOLD = '#ffd84a'

interface Star {
  x: number
  y: number
  vx: number
  vy: number
  spin: number
  size: number
  color: string
}

const box = (squash: number) => [
  { points: roundedBox(-0.8, -0.2 + squash, 0.8, 0.9, 0.08), fill: PAPER },
  { points: roundedBox(-0.13, -0.2 + squash, 0.13, 0.9, 0.03), fill: RIBBON, lineScale: 0.5 },
]

const lid = (open: number) => [
  { points: roundedBox(-0.92, -0.5, 0.92, -0.16, 0.08), fill: PAPER },
  { points: roundedBox(-0.13, -0.5, 0.13, -0.16, 0.03), fill: RIBBON, lineScale: 0.5 },
  { points: densify([[0, -0.5], [-0.55 - open * 0.3, -1.0 - open * 0.2], [-0.6, -0.55]]), fill: RIBBON },
  { points: densify([[0, -0.5], [0.55 + open * 0.3, -1.0 - open * 0.2], [0.6, -0.55]]), fill: RIBBON },
  { points: ring(0, -0.55, 0.16, 0.13, 10), fill: RIBBON },
]

export function GiftOpening({ opening }: { opening: Opening }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const prizeRef = useRef<HTMLDivElement>(null)
  const prizeCanvasRef = useRef<HTMLCanvasElement>(null)
  const revealed = useSeasonStore((store) => store.revealed)

  useEffect(() => {
    const canvas = canvasRef.current
    const context = canvas?.getContext('2d')
    if (!canvas || !context) {
      return
    }
    const ratio = Math.min(devicePixelRatio, MAX_PIXEL_RATIO)
    canvas.width = WIDTH * ratio
    canvas.height = HEIGHT * ratio
    const stars: Star[] = []
    let burst = false
    let frame = 0
    let previous = performance.now()
    const started = previous
    const draw = (now: number) => {
      const dt = Math.min(0.05, (now - previous) / 1000)
      previous = now
      const time = (now - started) / 1000
      if (time >= DURATION_S) {
        giftOpeningDone()
        return
      }
      frame = requestAnimationFrame(draw)
      const fade = Math.min(1, (DURATION_S - time) / 0.5)
      context.setTransform(ratio, 0, 0, ratio, 0, 0)
      context.clearRect(0, 0, WIDTH, HEIGHT)
      context.globalAlpha = fade
      const baseX = WIDTH / 2
      const baseY = HEIGHT - 30
      const shaking = time < SHAKE_S
      const popped = Math.max(0, time - SHAKE_S)
      if (!burst && !shaking) {
        burst = true
        const colors = [GOLD, '#ffffff', '#fff3a0', RIBBON, PAPER]
        for (let index = 0; index < 34; index++) {
          const angle = -Math.PI / 2 + (Math.random() - 0.5) * 2.2
          const speed = 140 + Math.random() * 260
          stars.push({ x: baseX, y: baseY - 18, vx: Math.cos(angle) * speed, vy: Math.sin(angle) * speed, spin: (Math.random() - 0.5) * 8, size: 3 + Math.random() * 6, color: colors[index % colors.length] })
        }
      }
      if (!shaking) {
        const glow = Math.max(0, 1 - popped / 2.2)
        const beam = context.createLinearGradient(baseX, baseY - 20, baseX, baseY - 220)
        beam.addColorStop(0, `rgba(255, 230, 140, ${0.75 * glow})`)
        beam.addColorStop(1, 'rgba(255, 230, 140, 0)')
        context.fillStyle = beam
        context.beginPath()
        context.moveTo(baseX - 16, baseY - 20)
        context.lineTo(baseX - 60, baseY - 230)
        context.lineTo(baseX + 60, baseY - 230)
        context.lineTo(baseX + 16, baseY - 20)
        context.closePath()
        context.fill()
      }
      stars.forEach((particle) => {
        particle.vy += 380 * dt
        particle.vx *= 1 - dt * 1.2
        particle.x += particle.vx * dt
        particle.y += particle.vy * dt
        context.save()
        context.translate(particle.x, particle.y)
        context.rotate(time * particle.spin)
        drawClayParts(context, [{ points: star(0, 0, 1, 0.42, 5), fill: particle.color, lineScale: 0.5 }], time, particle.size)
        context.restore()
      })
      const squash = shaking ? Math.abs(Math.sin(time * 30)) * 0.08 : Math.max(0, 0.18 - popped * 0.6)
      context.save()
      context.translate(baseX + (shaking ? Math.sin(time * 45) * 3 : 0), baseY)
      context.rotate(shaking ? Math.sin(time * 38) * 0.12 * (time / SHAKE_S) : 0)
      drawClayParts(context, box(squash), time, SCALE)
      context.restore()
      context.save()
      const lift = shaking ? 0 : popped
      context.translate(baseX + lift * 70, baseY - lift * 260 + lift * lift * 300)
      context.rotate(lift * 6)
      context.globalAlpha = fade * Math.max(0, 1 - lift / 1.1)
      drawClayParts(context, lid(Math.min(1, lift * 3)), time, SCALE)
      context.restore()
    }
    frame = requestAnimationFrame(draw)
    return () => cancelAnimationFrame(frame)
  }, [])

  useEffect(() => {
    const canvas = prizeCanvasRef.current
    if (!revealed || !canvas) {
      return
    }
    const preview = startCosmeticPreview(canvas, revealed.slot, { [revealed.slot]: revealed.id }, 200, revealed.id)
    preview.setActive(true)
    prizeRef.current?.animate(
      [
        { transform: 'translateY(70px) scale(0.2) rotate(-10deg)', opacity: 0, easing: 'cubic-bezier(.2,.9,.3,1.3)' },
        { transform: 'translateY(-10px) scale(1.12) rotate(4deg)', opacity: 1, offset: POP_S / (DURATION_S - SHAKE_S) },
        { transform: 'translateY(0) scale(1) rotate(0deg)', opacity: 1, offset: (POP_S * 1.6) / (DURATION_S - SHAKE_S) },
        { transform: 'translateY(-4px) scale(1)', opacity: 1, offset: 0.85 },
        { transform: 'translateY(-16px) scale(0.96)', opacity: 0 },
      ],
      { duration: (DURATION_S - SHAKE_S) * 1000, delay: SHAKE_S * 1000, fill: 'both' },
    )
    return () => preview.stop()
  }, [revealed])

  return (
    <div className="pointer-events-none fixed" style={{ left: opening.x - WIDTH / 2, top: opening.y + 28 - HEIGHT, width: WIDTH, height: HEIGHT, zIndex: LAYER_Z_INDEX }} aria-hidden="true">
      <canvas ref={canvasRef} className="absolute inset-0 size-full" />
      {revealed && (
        <div ref={prizeRef} className="absolute top-[18px] left-[35px] flex w-[150px] flex-col items-center" style={{ opacity: 0 }}>
          <canvas ref={prizeCanvasRef} className="size-[96px]" />
          <span className="mt-1 rounded-full border-2 border-[#1a1530] bg-white px-3 py-[2px] text-center text-[12px] font-bold text-[#1a1530] shadow-[0_3px_0_#1a1530]">{revealed.name}</span>
        </div>
      )}
    </div>
  )
}

