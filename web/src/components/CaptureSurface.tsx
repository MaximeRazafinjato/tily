import { useRef, useState, type FocusEvent, type KeyboardEvent, type PointerEvent } from 'react'
import { boxBetween, ShapeKind, textSize, type CaptureBox, type CaptureShape } from '../capture/captureShapes'
import { CaptureShapeView } from './CaptureShapeView'

interface CaptureSurfaceProps {
  image: string
  width: number
  height: number
  tool: ShapeKind
  color: string
  shapes: CaptureShape[]
  onAdd: (shape: CaptureShape) => void
  onCrop: (box: CaptureBox) => void
}

interface Point {
  x: number
  y: number
}

const MIN_BOX = 4
const MIN_ARROW = 8

const shapeBetween = (tool: ShapeKind, start: Point, end: Point, color: string): CaptureShape =>
  tool === ShapeKind.Arrow
    ? { kind: ShapeKind.Arrow, x1: start.x, y1: start.y, x2: end.x, y2: end.y, color }
    : boxBetween(tool === ShapeKind.Mask ? ShapeKind.Mask : ShapeKind.Frame, start.x, start.y, end.x, end.y, color)

const bigEnough = (shape: CaptureShape): boolean => {
  if (shape.kind === ShapeKind.Arrow) {
    return Math.hypot(shape.x2 - shape.x1, shape.y2 - shape.y1) >= MIN_ARROW
  }
  return shape.kind !== ShapeKind.Frame && shape.kind !== ShapeKind.Mask ? true : shape.width >= MIN_BOX && shape.height >= MIN_BOX
}

const dragged = (tool: ShapeKind): boolean => tool === ShapeKind.Frame || tool === ShapeKind.Mask || tool === ShapeKind.Arrow || tool === ShapeKind.Crop

export function CaptureSurface({ image, width, height, tool, color, shapes, onAdd, onCrop }: CaptureSurfaceProps) {
  const svgRef = useRef<SVGSVGElement>(null)
  const cancelled = useRef(false)
  const [start, setStart] = useState<Point | null>(null)
  const [preview, setPreview] = useState<CaptureShape | null>(null)
  const [writing, setWriting] = useState<Point | null>(null)
  const [text, setText] = useState('')

  const pointOf = (event: PointerEvent<SVGSVGElement>): Point => {
    const bounds = svgRef.current?.getBoundingClientRect()
    if (!bounds || bounds.width === 0 || bounds.height === 0) {
      return { x: 0, y: 0 }
    }
    return { x: Math.round(((event.clientX - bounds.left) * width) / bounds.width), y: Math.round(((event.clientY - bounds.top) * height) / bounds.height) }
  }
  const handlePointerDown = (event: PointerEvent<SVGSVGElement>) => {
    const point = pointOf(event)
    if (tool === ShapeKind.Marker) {
      onAdd({ kind: ShapeKind.Marker, x: point.x, y: point.y, note: '' })
    } else if (tool === ShapeKind.Text) {
      event.preventDefault()
      setText('')
      setWriting(point)
    } else {
      event.preventDefault()
      event.currentTarget.setPointerCapture(event.pointerId)
      setStart(point)
    }
  }
  const handlePointerMove = (event: PointerEvent<SVGSVGElement>) => {
    if (start && dragged(tool)) {
      setPreview(shapeBetween(tool, start, pointOf(event), color))
    }
  }
  const handlePointerUp = (event: PointerEvent<SVGSVGElement>) => {
    if (start && dragged(tool)) {
      const shape = shapeBetween(tool, start, pointOf(event), color)
      if (bigEnough(shape) && tool === ShapeKind.Crop && shape.kind === ShapeKind.Frame) {
        onCrop(shape)
      } else if (bigEnough(shape)) {
        onAdd(shape)
      }
    }
    setStart(null)
    setPreview(null)
  }
  const handleTextKeyDown = (event: KeyboardEvent<HTMLInputElement>) => {
    event.stopPropagation()
    if (event.key === 'Enter' || event.key === 'Escape') {
      event.preventDefault()
      cancelled.current = event.key === 'Escape'
      event.currentTarget.blur()
    }
  }
  const handleTextBlur = (event: FocusEvent<HTMLInputElement>) => {
    const written = event.currentTarget.value.trim()
    if (writing && written && !cancelled.current) {
      onAdd({ kind: ShapeKind.Text, x: writing.x, y: writing.y, text: written, color })
    }
    cancelled.current = false
    setWriting(null)
    setText('')
  }

  const numbers = shapes.reduce<number[]>((list, shape) => [...list, (list.at(-1) ?? 0) + (shape.kind === ShapeKind.Marker ? 1 : 0)], [])
  return (
    <div className="relative inline-block max-w-full select-none">
      <img src={image} alt="Capture à annoter" className="block max-h-[68vh] max-w-full select-none" draggable={false} />
      <svg
        ref={svgRef}
        data-capture-surface=""
        viewBox={`0 0 ${width} ${height}`}
        preserveAspectRatio="none"
        className={`absolute inset-0 h-full w-full touch-none ${tool === ShapeKind.Text ? 'cursor-text' : 'cursor-crosshair'}`}
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={handlePointerUp}
      >
        {shapes.map((shape, index) => (
          <CaptureShapeView key={index} shape={shape} number={numbers[index]} imageWidth={width} />
        ))}
        {preview && tool === ShapeKind.Crop && preview.kind === ShapeKind.Frame && (
          <rect data-capture-crop="" x={preview.x} y={preview.y} width={preview.width} height={preview.height} fill="rgb(255 255 255 / 0.08)" stroke="#ffffff" strokeWidth={Math.max(1, width / 600)} strokeDasharray={`${width / 120} ${width / 160}`} />
        )}
        {preview && tool !== ShapeKind.Crop && <CaptureShapeView shape={preview} number={0} imageWidth={width} />}
      </svg>
      {writing && (
        <input
          autoFocus
          aria-label="Texte à poser sur la capture"
          value={text}
          placeholder="Texte, puis Entrée"
          className="absolute min-w-[160px] -translate-y-1/2 rounded border border-tily-green bg-tily-panel px-2 py-[2px] font-semibold text-tily-ink outline-none"
          style={{ left: `${(writing.x * 100) / width}%`, top: `${(writing.y * 100) / height}%`, fontSize: `${Math.max(12, Math.min(18, textSize(width) / 2))}px` }}
          onChange={(event) => setText(event.target.value)}
          onKeyDown={handleTextKeyDown}
          onBlur={handleTextBlur}
        />
      )}
    </div>
  )
}
