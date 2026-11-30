import { useEffect, useRef, useState } from 'react'
import type { SleighPass } from '../bridge/seasonMessages'
import { drawClayParts } from '../companions/cosmetics/clayShapes'
import { giftParts, SLEIGH_WIDTH } from '../season/sleighDrawing'
import { drawBlobSleigh } from '../companions/winter/blobSleigh'

import { greetSleigh, openSleighGift, sleighPassed } from '../season/seasonActions'
import { useSeasonStore } from '../store/seasonStore'
import { GiftOpening } from './GiftOpening'

const FLIGHT_S = 9
const SLEIGH_SIZE = 24
const FLIGHT_Y = 46
const GRAVITY = 1400
const GIFT_SIZE = 13
const GREETING_MS = 2200
const LAYER_Z_INDEX = '16'
const STATUS_BAR_PX = 24
const GIFT_COLORS = ['#5ab4ff', '#3fae5a', '#c77dff']
const MAX_PIXEL_RATIO = 2

interface FallingGift {
  x: number
  y: number
  vy: number
  landed: boolean
  landedAt: number
}

interface Sparkle {
  x: number
  y: number
  life: number
  size: number
}

let landingX = 0.62
const LANDING_S = 0.3

const giftColor = (pass: SleighPass): string => GIFT_COLORS[pass.id.length % GIFT_COLORS.length]

const groundY = (): number => innerHeight - STATUS_BAR_PX - GIFT_SIZE * 0.9

const flightAt = (progress: number): { x: number; y: number } => {
  const width = SLEIGH_WIDTH * SLEIGH_SIZE
  return { x: -width + progress * (innerWidth + width * 1.6), y: FLIGHT_Y + Math.sin(progress * Math.PI * 4) * 10 }
}

function RestingGift({ pass }: { pass: SleighPass }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  useEffect(() => {
    const canvas = canvasRef.current
    const context = canvas?.getContext('2d')
    if (!canvas || !context) {
      return
    }
    const ratio = Math.min(devicePixelRatio, MAX_PIXEL_RATIO)
    canvas.width = 48 * ratio
    canvas.height = 48 * ratio
    let frame = 0
    const started = performance.now()
    const draw = (now: number) => {
      frame = requestAnimationFrame(draw)
      const time = (now - started) / 1000
      context.setTransform(ratio, 0, 0, ratio, 0, 0)
      context.clearRect(0, 0, 48, 48)
      context.translate(24, 28)
      context.rotate(Math.sin(time * 9) * 0.08 * (Math.sin(time * 1.3) > 0.6 ? 1 : 0))
      drawClayParts(context, giftParts(time, giftColor(pass)), time, GIFT_SIZE)
    }
    frame = requestAnimationFrame(draw)
    return () => cancelAnimationFrame(frame)
  }, [pass])
  const handleOpen = () => openSleighGift(pass.id, landingX * innerWidth, groundY())
  return (
    <button
      type="button"
      className="tily-gift-land fixed size-[48px] cursor-pointer"
      style={{ left: landingX * innerWidth - 24, top: groundY() - 28, zIndex: LAYER_Z_INDEX }}
      aria-label="Ouvrir le cadeau du Père Noël"
      data-tip="Cadeau du Père Noël"
      onClick={handleOpen}
    >
      <canvas ref={canvasRef} className="size-full" aria-hidden="true" />
    </button>
  )
}

function Flight({ pass }: { pass: SleighPass }) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const hitRef = useRef<HTMLButtonElement>(null)
  const [greeting, setGreeting] = useState<{ x: number; y: number } | null>(null)

  useEffect(() => {
    const canvas = canvasRef.current
    const context = canvas?.getContext('2d')
    if (!canvas || !context) {
      return
    }
    const ratio = Math.min(devicePixelRatio, MAX_PIXEL_RATIO)
    canvas.width = innerWidth * ratio
    canvas.height = innerHeight * ratio
    landingX = 0.35 + Math.random() * 0.4
    const sparkles: Sparkle[] = []
    let gift: FallingGift | null = null
    let previous = performance.now()
    const started = previous
    let frame = 0
    const step = (now: number) => {
      const dt = Math.min(0.05, (now - previous) / 1000)
      previous = now
      const time = (now - started) / 1000
      const progress = time / FLIGHT_S
      context.setTransform(ratio, 0, 0, ratio, 0, 0)
      context.clearRect(0, 0, innerWidth, innerHeight)
      const sleigh = flightAt(progress)
      if (progress < 1) {
        if (Math.random() < dt * 40) {
          sparkles.push({ x: sleigh.x - SLEIGH_SIZE * 1.6, y: sleigh.y + Math.random() * SLEIGH_SIZE * 0.8, life: 1, size: 2 + Math.random() * 3 })
        }
        drawBlobSleigh(context, sleigh.x, sleigh.y, SLEIGH_SIZE, time)
        const hit = hitRef.current
        if (hit) {
          hit.style.transform = `translate(${sleigh.x - SLEIGH_SIZE * 2}px, ${sleigh.y - SLEIGH_SIZE * 2.2}px)`
        }
        if (pass.gift && !gift && sleigh.x >= landingX * innerWidth) {
          gift = { x: landingX * innerWidth, y: sleigh.y, vy: -120, landed: false, landedAt: 0 }
        }
      }
      sparkles.forEach((sparkle) => {
        sparkle.life = Math.max(0, sparkle.life - dt * 1.2)
        sparkle.y += dt * 12
        context.globalAlpha = sparkle.life
        context.fillStyle = '#fff3a0'
        context.beginPath()
        context.arc(sparkle.x, sparkle.y, sparkle.size * sparkle.life, 0, Math.PI * 2)
        context.fill()
      })
      context.globalAlpha = 1
      for (let index = sparkles.length - 1; index >= 0; index--) {
        if (sparkles[index].life <= 0) {
          sparkles.splice(index, 1)
        }
      }
      if (gift) {
        if (!gift.landed) {
          gift.vy += GRAVITY * dt
          gift.y += gift.vy * dt
          if (gift.y >= groundY()) {
            gift.y = groundY()
            gift.landed = true
            gift.landedAt = time
          }
        }
        const squash = gift.landed ? Math.max(0, 1 - (time - gift.landedAt) / LANDING_S) : 0
        context.save()
        context.translate(gift.x, gift.y)
        context.rotate(gift.landed ? 0 : time * 4)
        context.scale(1 + squash * 0.2, 1 - squash * 0.4)
        drawClayParts(context, giftParts(time, giftColor(pass)), time, GIFT_SIZE)
        context.restore()
      }
      const flying = progress < 1 || sparkles.length > 0 || (gift !== null && !gift.landed)
      if (!flying) {
        sleighPassed(pass)
        return
      }
      frame = requestAnimationFrame(step)
    }
    frame = requestAnimationFrame(step)
    return () => cancelAnimationFrame(frame)
  }, [pass])

  useEffect(() => {
    if (!greeting) {
      return
    }
    const timer = setTimeout(() => setGreeting(null), GREETING_MS)
    return () => clearTimeout(timer)
  }, [greeting])

  const handleGreet = () => {
    const bounds = hitRef.current?.getBoundingClientRect()
    if (bounds) {
      setGreeting({ x: bounds.left + bounds.width * 0.1, y: bounds.bottom })
    }
    greetSleigh()
  }

  return (
    <>
      <canvas ref={canvasRef} className="pointer-events-none fixed inset-0 size-full" style={{ zIndex: LAYER_Z_INDEX }} aria-hidden="true" />
      <button ref={hitRef} type="button" className="fixed top-0 left-0 cursor-pointer rounded-full" style={{ width: SLEIGH_SIZE * SLEIGH_WIDTH, height: SLEIGH_SIZE * 3, zIndex: LAYER_Z_INDEX }} aria-label="Saluer le Père Noël" onClick={handleGreet} />
      {greeting && (
        <span className="tily-ho-ho pointer-events-none fixed rounded-full border-2 border-[#1a1530] bg-white px-3 py-1 text-[13px] font-bold text-[#c0303a]" style={{ left: greeting.x, top: greeting.y + 4, zIndex: LAYER_Z_INDEX }}>
          Ho ho ho !
        </span>
      )}
    </>
  )
}

export function SleighFlyby() {
  const sleigh = useSeasonStore((store) => store.sleigh)
  const gift = useSeasonStore((store) => store.gift)
  const opening = useSeasonStore((store) => store.opening)
  return (
    <>
      {sleigh && <Flight key={sleigh.id} pass={sleigh} />}
      {gift && !sleigh && opening?.pass !== gift.id && <RestingGift key={gift.id} pass={gift} />}
      {opening && <GiftOpening key={opening.pass} opening={opening} />}
    </>
  )
}
