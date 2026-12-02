export enum ShapeKind {
  Marker = 'marker',
  Frame = 'frame',
  Arrow = 'arrow',
  Text = 'text',
  Mask = 'mask',
  Crop = 'crop',
}

export interface CaptureMarker {
  kind: ShapeKind.Marker
  x: number
  y: number
  note: string
}

export interface CaptureBox {
  kind: ShapeKind.Frame | ShapeKind.Mask
  x: number
  y: number
  width: number
  height: number
  color: string
}

export interface CaptureArrow {
  kind: ShapeKind.Arrow
  x1: number
  y1: number
  x2: number
  y2: number
  color: string
}

export interface CaptureText {
  kind: ShapeKind.Text
  x: number
  y: number
  text: string
  color: string
}

export type CaptureShape = CaptureMarker | CaptureBox | CaptureArrow | CaptureText

export const MARKER_COLOR = '#7a9f8b'
export const MASK_COLOR = '#000000'
export const OUTLINE_COLOR = '#000000'

export const CAPTURE_COLORS: { name: string; value: string }[] = [
  { name: 'Rouge', value: '#e0604c' },
  { name: 'Jaune', value: '#e5b343' },
  { name: 'Vert', value: '#7a9f8b' },
  { name: 'Bleu', value: '#5b8def' },
]

const MIN_MARKER_RADIUS = 12
const MARKER_SCALE = 70
const MIN_TEXT_SIZE = 14
const TEXT_SCALE = 55
const HEAD_ANGLE = Math.PI / 7

export const markerRadius = (imageWidth: number): number => Math.max(MIN_MARKER_RADIUS, Math.round(imageWidth / MARKER_SCALE))

export const frameWidth = (imageWidth: number): number => Math.max(2, Math.round(imageWidth / 400))

export const textSize = (imageWidth: number): number => Math.max(MIN_TEXT_SIZE, Math.round(imageWidth / TEXT_SCALE))

export const outlineWidth = (imageWidth: number): number => Math.max(3, Math.round(textSize(imageWidth) / 5))

export const arrowHead = (arrow: CaptureArrow, imageWidth: number): [number, number][] => {
  const size = frameWidth(imageWidth) * 9
  const angle = Math.atan2(arrow.y2 - arrow.y1, arrow.x2 - arrow.x1)
  return [
    [arrow.x2, arrow.y2],
    [arrow.x2 - size * Math.cos(angle - HEAD_ANGLE), arrow.y2 - size * Math.sin(angle - HEAD_ANGLE)],
    [arrow.x2 - size * Math.cos(angle + HEAD_ANGLE), arrow.y2 - size * Math.sin(angle + HEAD_ANGLE)],
  ]
}

export const markersOf = (shapes: CaptureShape[]): CaptureMarker[] => shapes.filter((shape): shape is CaptureMarker => shape.kind === ShapeKind.Marker)

export const boxBetween = (kind: CaptureBox['kind'], startX: number, startY: number, endX: number, endY: number, color: string): CaptureBox => ({
  kind,
  x: Math.min(startX, endX),
  y: Math.min(startY, endY),
  width: Math.abs(endX - startX),
  height: Math.abs(endY - startY),
  color,
})

const MIN_CROP = 4

export const clampBox = (box: CaptureBox, width: number, height: number): CaptureBox | null => {
  const x = Math.max(0, box.x)
  const y = Math.max(0, box.y)
  const right = Math.min(width, box.x + box.width)
  const bottom = Math.min(height, box.y + box.height)
  return right - x < MIN_CROP || bottom - y < MIN_CROP ? null : { ...box, x, y, width: right - x, height: bottom - y }
}

export const shiftShape = (shape: CaptureShape, dx: number, dy: number): CaptureShape =>
  shape.kind === ShapeKind.Arrow ? { ...shape, x1: shape.x1 + dx, y1: shape.y1 + dy, x2: shape.x2 + dx, y2: shape.y2 + dy } : { ...shape, x: shape.x + dx, y: shape.y + dy }

export const notesOf = (shapes: CaptureShape[]): string[] => markersOf(shapes).map((marker, index) => `${index + 1}. ${marker.note.trim() || '(sans note)'}`)

const drawMarker = (context: CanvasRenderingContext2D, marker: CaptureMarker, number: number, radius: number): void => {
  context.beginPath()
  context.arc(marker.x, marker.y, radius, 0, Math.PI * 2)
  context.fillStyle = MARKER_COLOR
  context.fill()
  context.lineWidth = 2
  context.strokeStyle = '#ffffff'
  context.stroke()
  context.fillStyle = '#ffffff'
  context.font = `bold ${Math.round(radius * 1.1)}px Segoe UI, sans-serif`
  context.textAlign = 'center'
  context.textBaseline = 'middle'
  context.fillText(String(number), marker.x, marker.y + 1)
}

const drawArrow = (context: CanvasRenderingContext2D, arrow: CaptureArrow, imageWidth: number): void => {
  const head = arrowHead(arrow, imageWidth)
  context.strokeStyle = arrow.color
  context.fillStyle = arrow.color
  context.lineWidth = frameWidth(imageWidth)
  context.lineCap = 'round'
  context.beginPath()
  context.moveTo(arrow.x1, arrow.y1)
  context.lineTo((head[1][0] + head[2][0]) / 2, (head[1][1] + head[2][1]) / 2)
  context.stroke()
  context.beginPath()
  context.moveTo(head[0][0], head[0][1])
  context.lineTo(head[1][0], head[1][1])
  context.lineTo(head[2][0], head[2][1])
  context.closePath()
  context.fill()
}

const drawText = (context: CanvasRenderingContext2D, text: CaptureText, imageWidth: number): void => {
  context.font = `bold ${textSize(imageWidth)}px Segoe UI, sans-serif`
  context.textAlign = 'left'
  context.textBaseline = 'middle'
  context.lineJoin = 'round'
  context.lineWidth = outlineWidth(imageWidth)
  context.strokeStyle = OUTLINE_COLOR
  context.strokeText(text.text, text.x, text.y)
  context.fillStyle = text.color
  context.fillText(text.text, text.x, text.y)
}

export const drawShapes = (context: CanvasRenderingContext2D, shapes: CaptureShape[], imageWidth: number): void => {
  const radius = markerRadius(imageWidth)
  let number = 0
  for (const shape of shapes) {
    if (shape.kind === ShapeKind.Mask) {
      context.fillStyle = MASK_COLOR
      context.fillRect(shape.x, shape.y, shape.width, shape.height)
    } else if (shape.kind === ShapeKind.Frame) {
      context.strokeStyle = shape.color
      context.lineWidth = frameWidth(imageWidth)
      context.strokeRect(shape.x, shape.y, shape.width, shape.height)
    } else if (shape.kind === ShapeKind.Arrow) {
      drawArrow(context, shape, imageWidth)
    } else if (shape.kind === ShapeKind.Text) {
      drawText(context, shape, imageWidth)
    } else if (shape.kind === ShapeKind.Marker) {
      number += 1
      drawMarker(context, shape, number, radius)
    }
  }
}
