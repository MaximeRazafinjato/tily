import type { SiteBadge } from '../blobModel'
import { arc, drawClayParts, ring, TAU, type ClayPart } from './clayShapes'

const SIGN_TEXT = 'À relire !'
const SIGN_FILL = '#fff6c2'
const SIGN_EDGE = '#5a5a66'
const STICK = '#b07a44'
const NUMBER_INK = '#3a2f10'

const SITE_HELMET: ClayPart[] = [
  { points: arc(0, -0.72, 0.7, 0.7, Math.PI, TAU, 14), fill: '#ffc93c' },
  { points: ring(0, -0.76, 0.9, 0.13, 20), fill: '#e8a92a' },
]

const drawIssueNumber = (context: CanvasRenderingContext2D, issue: number, radius: number): void => {
  const label = `#${issue}`
  context.font = `800 ${Math.max(7, radius * (label.length > 4 ? 0.26 : 0.32))}px "Segoe UI", sans-serif`
  context.textAlign = 'center'
  context.textBaseline = 'middle'
  context.fillStyle = NUMBER_INK
  context.fillText(label, 0, -radius * 1.04)
}

const drawReviewSign = (context: CanvasRenderingContext2D, radius: number, time: number): void => {
  const wave = Math.sin(time * 6) * 0.08
  context.save()
  context.translate(radius * 0.95, -radius * 0.2)
  context.rotate(0.18 + wave)
  context.strokeStyle = STICK
  context.lineWidth = radius * 0.1
  context.lineCap = 'round'
  context.beginPath()
  context.moveTo(0, 0)
  context.lineTo(0, -radius * 1.5)
  context.stroke()
  context.font = `700 ${Math.max(8, radius * 0.34)}px "Segoe UI", sans-serif`
  const width = context.measureText(SIGN_TEXT).width + radius * 0.4
  const height = radius * 0.62
  context.fillStyle = SIGN_FILL
  context.strokeStyle = SIGN_EDGE
  context.lineWidth = radius * 0.06
  context.beginPath()
  context.roundRect(-width / 2, -radius * 1.5 - height, width, height, radius * 0.12)
  context.fill()
  context.stroke()
  context.fillStyle = NUMBER_INK
  context.textAlign = 'center'
  context.textBaseline = 'middle'
  context.fillText(SIGN_TEXT, 0, -radius * 1.5 - height / 2)
  context.restore()
}

export const drawSiteHat = (context: CanvasRenderingContext2D, site: SiteBadge, time: number, radius: number, top: number): void => {
  context.save()
  context.translate(0, (top + 1) * radius)
  drawClayParts(context, SITE_HELMET, time, radius)
  if (site.issue) {
    drawIssueNumber(context, site.issue, radius)
  }
  context.restore()
}

export const drawSiteSign = (context: CanvasRenderingContext2D, site: SiteBadge, time: number, radius: number): void => {
  if (site.review) {
    drawReviewSign(context, radius, time)
  }
}
