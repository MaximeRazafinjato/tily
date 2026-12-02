import { panesOf } from '../model/session'
import { useSessionStore } from '../store/sessionStore'
import { markTaskStep } from '../task/taskSteps'
import { numberArgument, type McpArguments } from './mcpArguments'

export const taskStep = (values: McpArguments, caller: string | undefined): unknown => {
  const workspace = useSessionStore.getState().session?.workspaces.find((candidate) => candidate.task && candidate.tabs.some((tab) => panesOf(tab.tree).some((pane) => pane.id === caller)))
  if (!workspace?.task) {
    throw new Error('Votre pane n’est pas dans un workspace de tâche de Tily.')
  }
  const steps = workspace.task.steps ?? []
  if (steps.length === 0) {
    throw new Error('Cette tâche n’a pas encore d’étapes : elles viennent de votre plan, une fois validé par l’utilisateur.')
  }
  const number = numberArgument(values, 'step')
  if (number === undefined || number < 1 || number > steps.length) {
    throw new Error(`Étape inconnue : donnez un numéro de 1 à ${steps.length}.`)
  }
  const done = values.done !== false
  markTaskStep(workspace.id, number - 1, done)
  const updated = steps.map((step, index) => ({ number: index + 1, text: step.text, done: index === number - 1 ? done : step.done }))
  return { step: number, done, steps: updated, message: `Étape ${number} ${done ? 'cochée' : 'décochée'} : ${updated.filter((step) => step.done).length}/${steps.length}.` }
}
