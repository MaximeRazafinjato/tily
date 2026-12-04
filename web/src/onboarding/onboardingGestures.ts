import { bridge } from '../bridge/bridge'
import { withTilyServer } from '../claude/claudeCli'
import { openSendToClaude } from '../claude/claudeSendActions'
import { activePane, activeTab, activeWorkspace } from '../model/session'
import { openProjectPicker } from '../project/projectOpenActions'
import { openReview } from '../review/reviewActions'
import { useSessionStore } from '../store/sessionStore'
import { closeAtelier } from '../task/atelierActions'
import { openNewTask } from '../task/taskActions'
import { focusPane } from '../terminal/terminalActions'
import { OnboardingStep } from './onboardingActions'

const activePaneId = (): string | undefined => {
  const { session } = useSessionStore.getState()
  const workspace = session ? activeWorkspace(session) : undefined
  return workspace ? activePane(activeTab(workspace)).id : undefined
}

const launchClaudeHere = (): void => {
  const pane = activePaneId()
  if (pane) {
    bridge.send({ type: 'terminal.input', pane, data: `${withTilyServer('claude')}\r` })
    focusPane(pane)
  }
}

const GESTURES: Record<OnboardingStep, () => void> = {
  [OnboardingStep.Project]: openProjectPicker,
  [OnboardingStep.Claude]: launchClaudeHere,
  [OnboardingStep.Task]: () => openNewTask(),
  [OnboardingStep.Show]: () => openSendToClaude(),
  [OnboardingStep.Review]: () => openReview(),
}

export const runOnboardingGesture = (step: OnboardingStep): void => {
  closeAtelier()
  GESTURES[step]()
}
