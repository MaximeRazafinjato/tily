import { capturePane } from '../capture/captureActions'

interface CaptureButtonProps {
  paneId: string
  className: string
}

export function CaptureButton({ paneId, className }: CaptureButtonProps) {
  const handleCapture = () => void capturePane(paneId)
  return (
    <button type="button" className={className} data-tip="Capturer ce pane et l’annoter pour Claude" aria-label="Capturer et annoter" onClick={handleCapture}>
      <svg width="12" height="12" viewBox="0 0 12 12" fill="none" stroke="currentColor" strokeWidth="1.2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path d="M1.5 4.5a1 1 0 0 1 1-1h1.3l.8-1.2h2.8l.8 1.2h1.3a1 1 0 0 1 1 1v4.5a1 1 0 0 1-1 1h-7a1 1 0 0 1-1-1Z" />
        <circle cx="6" cy="6.6" r="1.8" />
      </svg>
    </button>
  )
}
