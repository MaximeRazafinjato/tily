import { askAtelier } from '../atelier/missionActions'
import { bridge } from '../bridge/bridge'
import type { TaskTemplate } from '../bridge/atelierMessages'
import { taskBranch } from '../model/tasks'
import { useTaskStore } from '../store/taskStore'

export const loadTaskTemplates = (repository: string): Promise<TaskTemplate[]> =>
  askAtelier<{ templates: TaskTemplate[] }>('atelier.templates', (request) => bridge.send({ type: 'atelier.templates', request, path: repository })).then((reply) => reply.templates)

export const pickTaskTemplate = (template: TaskTemplate): void => {
  const { draft, changeDraft } = useTaskStore.getState()
  if (draft) {
    changeDraft({ title: template.title, brief: template.brief, planFirst: template.planFirst, template: template.id, issue: null, ...(draft.branchEdited ? {} : { branch: taskBranch(draft.team?.config.tasks.branch, template.title, null) }) })
  }
}
