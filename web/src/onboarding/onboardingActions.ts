import { create } from 'zustand'
import { bridge } from '../bridge/bridge'
import { useAgentStore } from '../store/agentStore'

export enum OnboardingStep {
  Project = 'project',
  Claude = 'claude',
  Task = 'task',
  Show = 'show',
  Review = 'review',
}

export const ONBOARDING_STEPS: OnboardingStep[] = [OnboardingStep.Project, OnboardingStep.Claude, OnboardingStep.Task, OnboardingStep.Show, OnboardingStep.Review]

export interface OnboardingState {
  done: OnboardingStep[]
  hidden: boolean
  wizardDoneUtc?: string | null
}

interface OnboardingStore {
  state: OnboardingState | null
  folded: boolean
}

export const useOnboardingStore = create<OnboardingStore>()(() => ({ state: null, folded: false }))

export const receiveOnboarding = (state: OnboardingState | undefined): void => {
  if (state) {
    useOnboardingStore.setState({ state })
  }
}

export const markOnboarding = (step: OnboardingStep): void => {
  const { state } = useOnboardingStore.getState()
  if (state && !state.done.includes(step)) {
    useOnboardingStore.setState({ state: { ...state, done: [...state.done, step] } })
    bridge.send({ type: 'onboarding.mark', name: step })
  }
}

export const hideOnboarding = (hidden: boolean): void => bridge.send({ type: 'onboarding.hide', enabled: hidden })

export const toggleOnboardingFold = (): void => useOnboardingStore.setState((current) => ({ folded: !current.folded }))

export const trackOnboardingClaude = (): (() => void) =>
  useAgentStore.subscribe((current) => {
    if (Object.values(current.agents).some((agent) => agent.agent === 'claude')) {
      markOnboarding(OnboardingStep.Claude)
    }
  })
