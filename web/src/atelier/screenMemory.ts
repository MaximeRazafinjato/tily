import { useAtelierStore } from '../store/atelierStore'
import { useSessionStore } from '../store/sessionStore'
import { useTaskStore } from '../store/taskStore'
import { openAtelierScreen } from './missionActions'

export enum RememberedScreen {
  Atelier = 'atelier',
  Missions = 'missions',
}

const currentScreen = (): RememberedScreen | null =>
  useAtelierStore.getState().screenOpen ? RememberedScreen.Missions : useTaskStore.getState().atelierOpen ? RememberedScreen.Atelier : null

const remember = (): void => {
  const screen = currentScreen()
  const { session, change } = useSessionStore.getState()
  if (session && (session.screen ?? null) !== screen) {
    change((draft) => {
      draft.screen = screen ?? undefined
    })
  }
}

const restore = (screen: string | undefined): void => {
  if (screen === RememberedScreen.Missions) {
    openAtelierScreen()
  } else if (screen === RememberedScreen.Atelier) {
    useTaskStore.getState().setAtelierOpen(true)
  }
}

export const trackRememberedScreen = (): (() => void) => {
  let restored = false
  const stopSession = useSessionStore.subscribe((state) => {
    if (!restored && state.session) {
      restored = true
      restore(state.session.screen)
    }
  })
  const stopTasks = useTaskStore.subscribe((state, previous) => {
    if (restored && state.atelierOpen !== previous.atelierOpen) {
      remember()
    }
  })
  const stopAtelier = useAtelierStore.subscribe((state, previous) => {
    if (restored && state.screenOpen !== previous.screenOpen) {
      remember()
    }
  })
  return () => {
    stopSession()
    stopTasks()
    stopAtelier()
  }
}
