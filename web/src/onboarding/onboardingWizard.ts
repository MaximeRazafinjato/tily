import { create } from 'zustand'
import { bridge } from '../bridge/bridge'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { installMcpServer } from '../mcp/mcpRequests'
import { activePane, activeTab, activeWorkspace, DEFAULT_SHELL } from '../model/session'
import { useHostStore } from '../store/hostStore'
import { useSessionStore } from '../store/sessionStore'
import { terminalRegistry } from '../terminal/terminalRegistry'
import { useOnboardingStore } from './onboardingActions'

export const WIZARD_STEPS = ['Projets', 'Outils', 'Claude Code', 'Visite'] as const

export interface ToolStatus {
  id: string
  label: string
  found: boolean
  hint: string
}

interface WizardState {
  open: boolean
  step: number
  tools: ToolStatus[] | null
  root: string | null
}

export const useWizardStore = create<WizardState>()(() => ({ open: false, step: 0, tools: null, root: null }))

const loadTools = (): void => {
  const request = newAgentRequest()
  const stop = listenReplies(request, (type, message) => {
    if (type === 'onboarding.tools') {
      stop()
      useWizardStore.setState({ tools: (message as { tools: ToolStatus[] }).tools })
    }
  })
  bridge.send({ type: 'onboarding.tools', request })
}

export const openOnboardingWizard = (): void => {
  bridge.send({ type: 'settings.get' })
  bridge.send({ type: 'projects.list' })
  useWizardStore.setState({ open: true, step: 0, tools: null, root: null })
  loadTools()
}

export const openWizardOnFirstLaunch = (freshSession: boolean): void => {
  if (freshSession && !useOnboardingStore.getState().state?.wizardDoneUtc) {
    openOnboardingWizard()
  }
}

export const finishOnboardingWizard = (): void => {
  useWizardStore.setState({ open: false })
  bridge.send({ type: 'onboarding.wizardDone' })
}

export const moveWizard = (step: number): void => useWizardStore.setState({ step: Math.max(0, Math.min(WIZARD_STEPS.length - 1, step)) })

export const changeWizardRoot = (root: string): void => useWizardStore.setState({ root })

export const saveWizardRoot = (): void => {
  const snapshot = useHostStore.getState().settingsSnapshot
  const root = useWizardStore.getState().root?.trim()
  if (snapshot && root && root !== snapshot.settings.projectsRoot) {
    bridge.send({ type: 'settings.save', settings: { ...snapshot.settings, projectsRoot: root } })
    bridge.send({ type: 'projects.list' })
  }
}

export const refreshWizardTools = (): void => {
  useWizardStore.setState({ tools: null })
  loadTools()
}

export const installAgentHooks = (): void => {
  bridge.send({ type: 'agents.installHooks' })
  bridge.send({ type: 'settings.get' })
}

export const activateMcpServer = (): void => {
  installMcpServer()
  bridge.send({ type: 'settings.get' })
}

export const signInForge = (command: string): void => {
  const { session, newTabAt } = useSessionStore.getState()
  const workspace = session ? activeWorkspace(session) : undefined
  if (!workspace) {
    return
  }
  newTabAt(activePane(activeTab(workspace)).path, DEFAULT_SHELL)
  const current = useSessionStore.getState().session
  const opened = current ? activeWorkspace(current) : undefined
  if (opened) {
    terminalRegistry.runAtStart(activePane(activeTab(opened)).id, command)
  }
  finishOnboardingWizard()
}
