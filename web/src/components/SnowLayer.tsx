import { useEffect, useRef } from 'react'
import { SnowIntensity } from '../bridge/seasonMessages'
import { startSnowLayer } from '../season/snowLayer'
import { useAppearanceStore } from '../store/appearanceStore'

const LAYER_Z_INDEX = 14

const intensityOf = (): SnowIntensity => useAppearanceStore.getState().ambiance?.season.snow ?? SnowIntensity.Off

export function SnowLayer() {
  const shown = useAppearanceStore((store) => Boolean(store.ambiance?.enabled && store.ambiance.season.snow !== SnowIntensity.Off))
  const canvasRef = useRef<HTMLCanvasElement>(null)

  useEffect(() => {
    const canvas = canvasRef.current
    return shown && canvas ? startSnowLayer(canvas, intensityOf) : undefined
  }, [shown])

  if (!shown) {
    return null
  }
  return <canvas ref={canvasRef} aria-hidden="true" className="pointer-events-none fixed inset-0 size-full" style={{ zIndex: LAYER_Z_INDEX }} />
}
