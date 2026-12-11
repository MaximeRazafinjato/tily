import { Spinner } from './Spinner'

interface SyncTransferButtonProps {
  label: string
  runningLabel: string
  running: boolean
  disabled: boolean
  className: string
  onClick: () => void
}

export function SyncTransferButton({ label, runningLabel, running, disabled, className, onClick }: SyncTransferButtonProps) {
  return (
    <button type="button" className={`${className} inline-flex items-center gap-1.5 ${running ? 'opacity-100!' : ''}`} aria-disabled={disabled} aria-busy={running} onClick={disabled ? undefined : onClick}>
      {running && <Spinner size={10} className="text-tily-green" />}
      {running ? runningLabel : label}
    </button>
  )
}
