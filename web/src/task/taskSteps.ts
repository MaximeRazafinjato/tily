import { askAtelier } from '../atelier/missionActions'
import { bridge } from '../bridge/bridge'
import { panesOf, type Workspace } from '../model/session'
import { REVIEWER_LABEL } from '../model/tasks'
import { useAgentStore } from '../store/agentStore'
import { useSessionStore } from '../store/sessionStore'

const asking = new Set<string>()

const planFirstPanes = (): { workspaceId: string; paneId: string }[] =>
  (useSessionStore.getState().session?.workspaces ?? [])
    .filter((workspace) => workspace.task?.planFirst && !workspace.task.steps?.length)
    .flatMap((workspace) =>
      workspace.tabs.flatMap((tab) => panesOf(tab.tree).filter((pane) => pane.label !== REVIEWER_LABEL).map((pane) => ({ workspaceId: workspace.id, paneId: pane.id }))),
    )

const readPlan = async (workspaceId: string, paneId: string): Promise<void> => {
  asking.add(paneId)
  try {
    const { steps } = await askAtelier<{ steps: string[] | null }>('atelier.plan', (request) => bridge.send({ type: 'atelier.plan', request, pane: paneId }))
    if (steps?.length) {
      useSessionStore.getState().change((session) => {
        const task = session.workspaces.find((workspace) => workspace.id === workspaceId)?.task
        if (task && !task.steps?.length) {
          task.steps = steps.map((text) => ({ text, done: false }))
        }
      })
    }
  } catch {
    return
  } finally {
    asking.delete(paneId)
  }
}

export const trackTaskSteps = (): (() => void) =>
  useAgentStore.subscribe((state, previous) => {
    if (state.agents === previous.agents) {
      return
    }
    for (const { workspaceId, paneId } of planFirstPanes()) {
      const now = state.agents[paneId]
      if (now && now.state !== previous.agents[paneId]?.state && !asking.has(paneId)) {
        void readPlan(workspaceId, paneId)
      }
    }
  })

export const markTaskStep = (workspaceId: string, index: number, done: boolean): void =>
  useSessionStore.getState().change((session) => {
    const step = session.workspaces.find((workspace) => workspace.id === workspaceId)?.task?.steps?.[index]
    if (step) {
      step.done = done
    }
  })

export const stepsDone = (workspace: Workspace): number => workspace.task?.steps?.filter((step) => step.done).length ?? 0
