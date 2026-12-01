export enum ShapeKind {
  Marker = 'marker',
  Frame = 'frame',
  Mask = 'mask',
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
}

export type CaptureShape = CaptureMarker | CaptureBox

export const MARKER_COLOR = '#7a9f8b'
export const FRAME_COLOR = '#e0604c'
export const MASK_COLOR = '#000000'
const MIN_MARKER_RADIUS = 12
const MARKER_SCALE = 70

export const markerRadius = (imageWidth: number): number => Math.max(MIN_MARKER_RADIUS, Math.round(imageWidth / MARKER_SCALE))

export const frameWidth = (imageWidth: number): number => Math.max(2, Math.round(imageWidth / 400))

export const markersOf = (shapes: CaptureShape[]): CaptureMarker[] => shapes.filter((shape): shape is CaptureMarker => shape.kind === ShapeKind.Marker)

export const boxBetween = (kind: CaptureBox['kind'], startX: number, startY: number, endX: number, endY: number): CaptureBox => ({
  kind,
  x: Math.min(startX, endX),
  y: Math.min(startY, endY),
  width: Math.abs(endX - startX),
  height: Math.abs(endY - startY),
})

export const notesOf = (shapes: CaptureShape[]): string[] => markersOf(shapes).map((marker, index) => `${index + 1}. ${marker.note.trim() || '(sans note)'}`)

export const drawShapes = (context: CanvasRenderingContext2D, shapes: CaptureShape[], imageWidth: number): void => {
  const radius = markerRadius(imageWidth)
  let number = 0
  for (const shape of shapes) {
    if (shape.kind === ShapeKind.Mask) {
      context.fillStyle = MASK_COLOR
      context.fillRect(shape.x, shape.y, shape.width, shape.height)
    } else if (shape.kind === ShapeKind.Frame) {
      context.strokeStyle = FRAME_COLOR
      context.lineWidth = frameWidth(imageWidth)
      context.strokeRect(shape.x, shape.y, shape.width, shape.height)
    } else {
      number += 1
      context.beginPath()
      context.arc(shape.x, shape.y, radius, 0, Math.PI * 2)
      context.fillStyle = MARKER_COLOR
      context.fill()
      context.lineWidth = 2
      context.strokeStyle = '#ffffff'
      context.stroke()
      context.fillStyle = '#ffffff'
      context.font = `bold ${Math.round(radius * 1.1)}px Segoe UI, sans-serif`
      context.textAlign = 'center'
      context.textBaseline = 'middle'
      context.fillText(String(number), shape.x, shape.y + 1)
    }
  }
}
