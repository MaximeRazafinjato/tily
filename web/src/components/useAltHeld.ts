import { useEffect, useState } from 'react'

const isAltAlone = (event: KeyboardEvent): boolean => event.key === 'Alt' && !event.ctrlKey && !event.shiftKey && !event.metaKey

export const useAltHeld = (): boolean => {
  const [held, setHeld] = useState(false)

  useEffect(() => {
    const handleKeyDown = (event: KeyboardEvent) => {
      if (!isAltAlone(event)) {
        setHeld(false)
      } else if (!event.repeat) {
        setHeld(true)
      }
    }
    const handleRelease = () => setHeld(false)
    const handleKeyUp = (event: KeyboardEvent) => {
      if (event.key === 'Alt') {
        handleRelease()
      }
    }
    window.addEventListener('keydown', handleKeyDown, true)
    window.addEventListener('keyup', handleKeyUp, true)
    window.addEventListener('blur', handleRelease)
    return () => {
      window.removeEventListener('keydown', handleKeyDown, true)
      window.removeEventListener('keyup', handleKeyUp, true)
      window.removeEventListener('blur', handleRelease)
    }
  }, [])

  return held
}
