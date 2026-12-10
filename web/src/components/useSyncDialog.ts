import { useEffect, useState, type KeyboardEvent, type MouseEvent, type RefObject } from 'react'
import { syncDialogOpen } from '../store/syncStore'
import { keepTabInside } from './focusTrap'

const ARM_DELAY_MS = 600
const ESCAPE_KEY = 'Escape'

export const useSyncDialogFocus = (initial: RefObject<HTMLElement | null>): void => {
  useEffect(() => {
    const previous = document.activeElement instanceof HTMLElement && document.activeElement !== document.body ? document.activeElement : null
    initial.current?.focus()
    return () => {
      if (previous?.isConnected && !syncDialogOpen()) {
        previous.focus()
      }
    }
  }, [initial])
}

export const useSyncArmed = (): boolean => {
  const [armed, setArmed] = useState(false)

  useEffect(() => {
    const timer = setTimeout(() => setArmed(true), ARM_DELAY_MS)
    return () => clearTimeout(timer)
  }, [])

  return armed
}

export const keepSyncDialogFocus = (event: MouseEvent<HTMLElement>): void => {
  if (event.target === event.currentTarget) {
    event.preventDefault()
  }
}

export const syncDialogKeyDown =
  (onEscape?: () => void) =>
  (event: KeyboardEvent<HTMLElement>): void => {
    if (event.key === ESCAPE_KEY) {
      event.preventDefault()
      event.stopPropagation()
      onEscape?.()
      return
    }
    keepTabInside(event)
  }
