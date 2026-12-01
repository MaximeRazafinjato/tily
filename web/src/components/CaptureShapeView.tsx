import { arrowHead, frameWidth, MARKER_COLOR, markerRadius, MASK_COLOR, OUTLINE_COLOR, outlineWidth, ShapeKind, textSize, type CaptureShape } from '../capture/captureShapes'

interface CaptureShapeViewProps {
  shape: CaptureShape
  number: number
  imageWidth: number
}

export function CaptureShapeView({ shape, number, imageWidth }: CaptureShapeViewProps) {
  if (shape.kind === ShapeKind.Mask) {
    return <rect x={shape.x} y={shape.y} width={shape.width} height={shape.height} fill={MASK_COLOR} />
  }
  if (shape.kind === ShapeKind.Frame) {
    return <rect x={shape.x} y={shape.y} width={shape.width} height={shape.height} fill="none" stroke={shape.color} strokeWidth={frameWidth(imageWidth)} />
  }
  if (shape.kind === ShapeKind.Arrow) {
    const head = arrowHead(shape, imageWidth)
    return (
      <g data-capture-arrow="">
        <line x1={shape.x1} y1={shape.y1} x2={(head[1][0] + head[2][0]) / 2} y2={(head[1][1] + head[2][1]) / 2} stroke={shape.color} strokeWidth={frameWidth(imageWidth)} strokeLinecap="round" />
        <polygon points={head.map((point) => point.join(',')).join(' ')} fill={shape.color} />
      </g>
    )
  }
  if (shape.kind === ShapeKind.Text) {
    return (
      <text
        data-capture-text=""
        x={shape.x}
        y={shape.y}
        fill={shape.color}
        stroke={OUTLINE_COLOR}
        strokeWidth={outlineWidth(imageWidth)}
        strokeLinejoin="round"
        paintOrder="stroke"
        fontSize={textSize(imageWidth)}
        fontWeight="bold"
        fontFamily="Segoe UI, sans-serif"
        dominantBaseline="middle"
      >
        {shape.text}
      </text>
    )
  }
  const radius = markerRadius(imageWidth)
  return (
    <g data-capture-marker={number}>
      <circle cx={shape.x} cy={shape.y} r={radius} fill={MARKER_COLOR} stroke="#ffffff" strokeWidth={2} />
      <text x={shape.x} y={shape.y + 1} fill="#ffffff" fontSize={Math.round(radius * 1.1)} fontWeight="bold" textAnchor="middle" dominantBaseline="middle">
        {number}
      </text>
    </g>
  )
}
