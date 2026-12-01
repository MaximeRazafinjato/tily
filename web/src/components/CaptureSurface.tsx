import { useRef, useState, type PointerEvent } from 'react'
import { boxBetween, FRAME_COLOR, frameWidth, MARKER_COLOR, markerRadius, MASK_COLOR, ShapeKind, type CaptureBox, type CaptureShape } from '../capture/captureShapes'

interface CaptureSurfaceProps {
  image: string
  width: number
  height: number
  tool: ShapeKind
  shapes: CaptureShape[]
  onAdd: (shape: CaptureShape) => void
}

interface DragStart {
  x: number
  y: number
}

const MIN_BOX = 4

function BoxShape({ box, imageWidth }: { box: CaptureBox; imageWidth: number }) {
  return box.kind === ShapeKind.Mask ? (
    <rect x={box.x} y={box.y} width={box.width} height={box.height} fill={MASK_COLOR} />
  ) : (
    <rect x={box.x} y={box.y} width={box.width} height={box.height} fill="none" stroke={FRAME_COLOR} strokeWidth={frameWidth(imageWidth)} />
  )
}

export function CaptureSurface({ image, width, height, tool, shapes, onAdd }: CaptureSurfaceProps) {
  const svgRef = useRef<SVGSVGElement>(null)
  const [start, setStart] = useState<DragStart | null>(null)
  const [preview, setPreview] = useState<CaptureBox | null>(null)
  const radius = markerRadius(width)

  const pointOf = (event: PointerEvent<SVGSVGElement>): DragStart => {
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
      return
    }
    event.currentTarget.setPointerCapture(event.pointerId)
    setStart(point)
  }
  const handlePointerMove = (event: PointerEvent<SVGSVGElement>) => {
    if (start && tool !== ShapeKind.Marker) {
      const point = pointOf(event)
      setPreview(boxBetween(tool, start.x, start.y, point.x, point.y))
    }
  }
  const handlePointerUp = (event: PointerEvent<SVGSVGElement>) => {
    if (start && tool !== ShapeKind.Marker) {
      const point = pointOf(event)
      const box = boxBetween(tool, start.x, start.y, point.x, point.y)
      if (box.width >= MIN_BOX && box.height >= MIN_BOX) {
        onAdd(box)
      }
    }
    setStart(null)
    setPreview(null)
  }

  const numbers = shapes.reduce<number[]>((list, shape) => [...list, (list.at(-1) ?? 0) + (shape.kind === ShapeKind.Marker ? 1 : 0)], [])
  return (
    <div className="relative inline-block max-w-full">
      <img src={image} alt="Capture à annoter" className="block max-h-[68vh] max-w-full select-none" draggable={false} />
      <svg
        ref={svgRef}
        data-capture-surface=""
        viewBox={`0 0 ${width} ${height}`}
        preserveAspectRatio="none"
        className="absolute inset-0 h-full w-full cursor-crosshair touch-none"
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={handlePointerUp}
      >
        {shapes.map((shape, index) => {
          if (shape.kind !== ShapeKind.Marker) {
            return <BoxShape key={index} box={shape} imageWidth={width} />
          }
          return (
            <g key={index} data-capture-marker={numbers[index]}>
              <circle cx={shape.x} cy={shape.y} r={radius} fill={MARKER_COLOR} stroke="#ffffff" strokeWidth={2} />
              <text x={shape.x} y={shape.y + 1} fill="#ffffff" fontSize={Math.round(radius * 1.1)} fontWeight="bold" textAnchor="middle" dominantBaseline="middle">
                {numbers[index]}
              </text>
            </g>
          )
        })}
        {preview && <BoxShape box={preview} imageWidth={width} />}
      </svg>
    </div>
  )
}
