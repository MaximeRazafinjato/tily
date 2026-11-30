import { CompanionSkin } from '../cosmeticCatalog'
import { clayLine, densify, drawClayParts, drawClayShape, hashUnit, INK, puff, ring, roundedBox, star, TAU, type ClayPart } from '../clayShapes'
import { fillBody, insideBody, radialFill, strokeBody, type SkinStyle } from '../skinPaint'

const SNOW = '#ffffff'
const SNOW_SHADE = '#d8e6f5'
const COAL = '#2a2633'
const CARROT = '#ff8a3a'
const GINGER = '#c8834a'
const GINGER_DARK = '#9a5a2a'
const ICING = '#ffffff'
const GUMDROPS = ['#e0404a', '#3fae5a', '#ffd84a']
const SWEATER = '#d0343e'
const KNIT_LIGHT = '#ffffff'
const KNIT_GREEN = '#2c8a45'
const BAUBLE_LIGHT = '#ff8a8a'
const BAUBLE_DARK = '#a01828'
const GOLD = '#ffd84a'
const GOLD_DARK = '#c99a20'
const PAPER = '#5ab4ff'
const PAPER_STRIPE = '#a8d8ff'
const RIBBON = '#e0404a'
const TIN_RED = '#e0504a'
const TIN_BLUE = '#4a7ad8'
const RIVET = '#e8e8f0'
const KEY = '#c9cdd8'
const WOOD = '#9a6a3a'

const snowman: SkinStyle = {
  paint: (context, { points, radius, line }) => {
    fillBody(context, points, SNOW)
    insideBody(context, points, () => {
      context.fillStyle = SNOW_SHADE
      context.beginPath()
      context.ellipse(radius * 0.35, radius * 0.55, radius * 0.9, radius * 0.6, -0.3, 0, TAU)
      context.fill()
      for (let index = 0; index < 10; index++) {
        context.fillStyle = 'rgba(200, 220, 240, 0.6)'
        context.beginPath()
        context.arc((hashUnit(index, 2, 9) * 2 - 1) * radius * 0.8, (hashUnit(index, 3, 9) * 2 - 1) * radius * 0.8, radius * 0.04, 0, TAU)
        context.fill()
      }
    })
    strokeBody(context, points, INK, line)
  },
  front: (context, { radius, time }) => {
    const parts: ClayPart[] = [
      ...[0.38, 0.66].map((y): ClayPart => ({ points: ring(0, y, 0.08, 0.08, 8), fill: COAL, lineScale: 0.4 })),
      { points: densify([[-0.02, 0.04 + Math.sin(time * 2) * 0.01], [0.38, 0.13], [-0.02, 0.22]]), fill: CARROT, lineScale: 0.6 },
    ]
    drawClayParts(context, parts, time, radius)
  },
  eyeColor: () => COAL,
}

const gingerbread: SkinStyle = {
  paint: (context, { points, radius, line, time }) => {
    fillBody(context, points, GINGER)
    insideBody(context, points, () => {
      context.fillStyle = GINGER_DARK
      for (let index = 0; index < 14; index++) {
        context.beginPath()
        context.arc((hashUnit(index, 5, 1) * 2 - 1) * radius * 0.85, (hashUnit(index, 6, 1) * 2 - 1) * radius * 0.85, radius * 0.025, 0, TAU)
        context.fill()
      }
      context.strokeStyle = ICING
      context.lineWidth = radius * 0.07
      context.lineCap = 'round'
      context.beginPath()
      points.forEach(([x, y], index) => {
        const wave = 1 + Math.sin(index * 2.2 + time) * 0.035
        const target: [number, number] = [x * 0.8 * wave, y * 0.8 * wave]
        if (index === 0) {
          context.moveTo(...target)
        } else {
          context.lineTo(...target)
        }
      })
      context.closePath()
      context.stroke()
    })
    strokeBody(context, points, INK, line)
  },
  front: (context, { radius, time }) => {
    drawClayParts(context, [0.42, 0.7].map((y, index): ClayPart => ({ points: ring(0, y, 0.09, 0.08, 8), fill: GUMDROPS[index], lineScale: 0.5 })), time, radius)
  },
}

const uglySweater: SkinStyle = {
  paint: (context, { points, radius, line, time }) => {
    fillBody(context, points, SWEATER)
    insideBody(context, points, () => {
      const cell = radius * 0.16
      const offset = (time * radius * 0.25) % (cell * 4)
      context.fillStyle = KNIT_LIGHT
      for (let column = -8; column < 8; column++) {
        const x = column * cell + offset
        context.beginPath()
        context.moveTo(x, -radius * 0.42)
        context.lineTo(x + cell / 2, -radius * 0.58)
        context.lineTo(x + cell, -radius * 0.42)
        context.lineTo(x + cell / 2, -radius * 0.32)
        context.closePath()
        context.fill()
      }
      for (let column = -4; column < 4; column++) {
        const x = column * cell * 2.4 + offset * 0.6
        drawClayShape(context, [[0, -1], [0.8, 0.6], [-0.8, 0.6]], x, radius * 0.08, cell * 1.4, 0, KNIT_GREEN, 1, 0)
        drawClayShape(context, star(0, 0, 1, 0.4, 5), x + cell * 1.2, radius * 0.1, cell * 0.5, 0, KNIT_LIGHT, 1, 0)
      }
      context.fillStyle = KNIT_GREEN
      context.fillRect(-radius * 2, radius * 0.58, radius * 4, radius * 0.1)
      context.fillStyle = 'rgba(0, 0, 0, 0.18)'
      for (let rib = -12; rib < 12; rib++) {
        context.fillRect(rib * radius * 0.12, radius * 0.72, radius * 0.05, radius * 0.4)
      }
    })
    strokeBody(context, points, INK, line)
  },
}

const bauble: SkinStyle = {
  paint: (context, { points, radius, line, time }) => {
    fillBody(context, points, radialFill(context, -radius * 0.35, -radius * 0.4, radius * 0.1, radius * 1.4, [[0, BAUBLE_LIGHT], [0.5, '#e0303a'], [1, BAUBLE_DARK]]))
    insideBody(context, points, () => {
      context.fillStyle = 'rgba(255, 255, 255, 0.75)'
      context.beginPath()
      context.ellipse(-radius * 0.45, -radius * 0.45, radius * 0.22, radius * 0.12, -0.7, 0, TAU)
      context.fill()
      context.fillStyle = GOLD
      context.fillRect(-radius * 2, radius * 0.18, radius * 4, radius * 0.12)
      for (let index = 0; index < 8; index++) {
        const twinkle = 0.5 + 0.5 * Math.sin(time * 4 + index * 1.3)
        drawClayShape(context, star(0, 0, 1, 0.35), -radius * 0.9 + index * radius * 0.26, radius * 0.24, radius * 0.06 * twinkle, 0, '#fff7c0', twinkle, 0)
      }
    })
    strokeBody(context, points, INK, line)
  },
  back: (context, { radius, time }) => {
    drawClayParts(context, [{ stroke: [[0, -1.1], [0, -1.55]], color: GOLD_DARK, width: 0.03, bare: true }, { points: roundedBox(-0.2, -1.12, 0.2, -0.88, 0.04), fill: GOLD }, { stroke: [[-0.08, -1.12], [0, -1.3], [0.08, -1.12]], color: GOLD_DARK, width: 0.05 }], time, radius)
  },
}

const iceCrystal: SkinStyle = {
  paint: (context, { points, radius, line, time }) => {
    fillBody(context, points, 'rgba(180, 225, 255, 0.62)')
    insideBody(context, points, () => {
      context.strokeStyle = 'rgba(255, 255, 255, 0.75)'
      context.lineWidth = radius * 0.035
      for (let index = 0; index < 7; index++) {
        const angle = (index / 7) * TAU + 0.3
        context.beginPath()
        context.moveTo(Math.cos(angle) * radius * 0.15, Math.sin(angle) * radius * 0.15 + radius * 0.1)
        context.lineTo(Math.cos(angle) * radius * 1.2, Math.sin(angle) * radius * 1.2)
        context.stroke()
      }
      const glint = ((time * 0.4) % 1.4) - 0.2
      context.fillStyle = 'rgba(255, 255, 255, 0.5)'
      context.save()
      context.rotate(-0.6)
      context.fillRect((glint * 2 - 1) * radius * 1.4, -radius * 2, radius * 0.18, radius * 4)
      context.restore()
    })
    context.save()
    context.shadowColor = '#bfe6ff'
    context.shadowBlur = radius * 0.4
    strokeBody(context, points, '#5aa0d8', line)
    context.restore()
  },
  eyeColor: () => '#1a3a6a',
}

const giftWrap: SkinStyle = {
  paint: (context, { points, radius, line }) => {
    fillBody(context, points, PAPER)
    insideBody(context, points, () => {
      context.save()
      context.rotate(-0.5)
      context.fillStyle = PAPER_STRIPE
      for (let stripe = -10; stripe < 10; stripe++) {
        context.fillRect(stripe * radius * 0.3, -radius * 2, radius * 0.1, radius * 4)
      }
      context.restore()
      context.fillStyle = RIBBON
      context.fillRect(-radius * 0.14, -radius * 2, radius * 0.28, radius * 4)
      context.fillRect(-radius * 2, radius * 0.36, radius * 4, radius * 0.26)
    })
    strokeBody(context, points, INK, line)
  },
  front: (context, { radius, time }) => {
    const bounce = Math.sin(time * 3) * 0.04
    drawClayParts(
      context,
      [
        { points: densify([[0, -0.92], [-0.55, -1.32 - bounce], [-0.62, -0.96]]), fill: RIBBON },
        { points: densify([[0, -0.92], [0.55, -1.32 + bounce], [0.62, -0.96]]), fill: RIBBON },
        { points: ring(0, -0.94, 0.14, 0.12, 10), fill: RIBBON },
      ],
      time,
      radius,
    )
  },
}

const christmasSpirit: SkinStyle = {
  paint: (context, { points, radius, time }) => {
    context.save()
    context.shadowColor = '#ffe58a'
    context.shadowBlur = radius * (0.7 + 0.2 * Math.sin(time * 2))
    fillBody(context, points, radialFill(context, 0, 0, radius * 0.1, radius * 1.3, [[0, 'rgba(255, 250, 220, 0.95)'], [0.6, 'rgba(255, 216, 74, 0.7)'], [1, 'rgba(255, 180, 40, 0.35)']]))
    context.restore()
    insideBody(context, points, () => {
      for (let index = 0; index < 10; index++) {
        const rise = (time * 0.3 + hashUnit(index, 1, 3)) % 1
        drawClayShape(context, star(0, 0, 1, 0.35), (hashUnit(index, 2, 3) * 2 - 1) * radius * 0.8, radius * (0.9 - rise * 1.9), radius * 0.07 * (1 - rise), 0, '#ffffff', 1 - rise, 0)
      }
    })
    strokeBody(context, points, 'rgba(255, 200, 80, 0.9)', clayLine(radius) * 0.6)
  },
  eyeColor: () => '#8a5a10',
  glow: true,
}

const windUpToy: SkinStyle = {
  paint: (context, { points, radius, line }) => {
    fillBody(context, points, TIN_RED)
    insideBody(context, points, () => {
      context.fillStyle = TIN_BLUE
      context.fillRect(-radius * 2, radius * 0.25, radius * 4, radius * 2)
      context.fillStyle = GOLD
      context.fillRect(-radius * 2, radius * 0.18, radius * 4, radius * 0.14)
      context.fillStyle = RIVET
      for (let index = -4; index <= 4; index++) {
        context.beginPath()
        context.arc(index * radius * 0.22, radius * 0.25, radius * 0.035, 0, TAU)
        context.fill()
      }
      context.fillStyle = '#ffe08a'
      ;[-1, 1].forEach((side) => {
        context.beginPath()
        context.arc(side * radius * 0.55, radius * 0.62, radius * 0.1, 0, TAU)
        context.fill()
      })
    })
    strokeBody(context, points, INK, line)
  },
  back: (context, { radius, time }) => {
    const turn = time * 3
    const wing = (angle: number): ClayPart => {
      const spread = Math.abs(Math.cos(angle))
      return { points: densify([[1.18, -0.1], [1.18 + 0.12, -0.1 - 0.34 * spread], [1.18 + 0.36 * 0.5, -0.1 - 0.4 * spread], [1.18 + 0.3, -0.1], [1.18 + 0.36 * 0.5, -0.1 + 0.4 * spread], [1.18 + 0.12, -0.1 + 0.34 * spread]]), fill: KEY }
    }
    drawClayParts(context, [{ points: roundedBox(0.86, -0.17, 1.24, -0.03, 0.04), fill: KEY }, wing(turn), { points: ring(1.2, -0.1, 0.08, 0.08, 8), fill: GOLD, lineScale: 0.6 }], time, radius)
  },
}

const blownGlass: SkinStyle = {
  paint: (context, { points, radius, line, hue, time }) => {
    fillBody(context, points, `hsla(${hue}, 70%, 70%, 0.55)`)
    insideBody(context, points, () => {
      context.lineCap = 'round'
      ;[['#ffffff', 0.13], [`hsl(${(hue + 40) % 360}, 85%, 62%)`, 0.09]].forEach(([color, width]) => {
        context.strokeStyle = String(color)
        context.lineWidth = radius * Number(width)
        context.beginPath()
        for (let step = 0; step <= 40; step++) {
          const progress = step / 40
          const angle = progress * TAU * 1.6 + time * 0.6
          const reach = radius * (0.1 + progress * 0.85)
          const x = Math.cos(angle) * reach
          const y = Math.sin(angle) * reach * 0.9
          if (step === 0) {
            context.moveTo(x, y)
          } else {
            context.lineTo(x, y)
          }
        }
        context.stroke()
      })
      context.fillStyle = 'rgba(255, 255, 255, 0.85)'
      context.beginPath()
      context.ellipse(-radius * 0.45, -radius * 0.5, radius * 0.2, radius * 0.09, -0.7, 0, TAU)
      context.fill()
      context.beginPath()
      context.arc(-radius * 0.18, -radius * 0.68, radius * 0.045, 0, TAU)
      context.fill()
    })
    strokeBody(context, points, INK, line)
  },
}

const snowGlobe: SkinStyle = {
  paint: (context, { points, radius, line, color, time }) => {
    fillBody(context, points, color)
    strokeBody(context, points, INK, line)
    context.save()
    context.fillStyle = 'rgba(255, 255, 255, 0.85)'
    for (let index = 0; index < 22; index++) {
      const fall = (time * (0.12 + hashUnit(index, 4, 2) * 0.1) + hashUnit(index, 5, 2)) % 1
      const x = (hashUnit(index, 6, 2) * 2 - 1) * radius * 1.2 + Math.sin(time * 1.5 + index) * radius * 0.1
      const y = -radius * 1.3 + fall * radius * 2.3
      context.beginPath()
      context.arc(x, y, radius * 0.035, 0, TAU)
      context.fill()
    }
    context.restore()
  },
  back: (context, { radius, time }) => {
    drawClayParts(context, [{ points: roundedBox(-1.15, 0.86, 1.15, 1.22, 0.1), fill: WOOD }, { points: roundedBox(-0.95, 0.94, 0.95, 1.06, 0.04), fill: GOLD, lineScale: 0.5 }], time, radius)
  },
  front: (context, { radius, time }) => {
    context.save()
    context.fillStyle = 'rgba(200, 230, 255, 0.16)'
    context.strokeStyle = 'rgba(26, 21, 48, 0.7)'
    context.lineWidth = clayLine(radius) * 0.7
    context.beginPath()
    context.arc(0, -radius * 0.05, radius * 1.42, Math.PI * 0.82, Math.PI * 2.18)
    context.fill()
    context.stroke()
    context.fillStyle = 'rgba(255, 255, 255, 0.6)'
    context.beginPath()
    context.ellipse(-radius * 0.75, -radius * 0.8, radius * 0.25, radius * 0.1, -0.8, 0, TAU)
    context.fill()
    context.restore()
    drawClayParts(context, [{ points: puff(0, 0.94, 1.2, 0.1, 9, 0.06), fill: SNOW, lineScale: 0.5 }], time, radius)
  },
}

export const WINTER_SKINS: Partial<Record<CompanionSkin, SkinStyle>> = {
  [CompanionSkin.Snowman]: snowman,
  [CompanionSkin.Gingerbread]: gingerbread,
  [CompanionSkin.UglySweater]: uglySweater,
  [CompanionSkin.Bauble]: bauble,
  [CompanionSkin.IceCrystal]: iceCrystal,
  [CompanionSkin.GiftWrap]: giftWrap,
  [CompanionSkin.ChristmasSpirit]: christmasSpirit,
  [CompanionSkin.WindUpToy]: windUpToy,
  [CompanionSkin.BlownGlass]: blownGlass,
  [CompanionSkin.SnowGlobe]: snowGlobe,
}

