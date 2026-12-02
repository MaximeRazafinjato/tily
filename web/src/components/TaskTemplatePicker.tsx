import { useEffect, useState } from 'react'
import type { TaskTemplate } from '../bridge/atelierMessages'
import { loadTaskTemplates, pickTaskTemplate } from '../task/taskTemplates'

interface TaskTemplatePickerProps {
  repository: string
  chosen: string | null
}

export function TaskTemplatePicker({ repository, chosen }: TaskTemplatePickerProps) {
  const [templates, setTemplates] = useState<TaskTemplate[] | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let alive = true
    loadTaskTemplates(repository).then(
      (loaded) => alive && setTemplates(loaded),
      (failure: Error) => alive && setError(failure.message),
    )
    return () => {
      alive = false
    }
  }, [repository])

  return (
    <div data-task-templates="" className="flex flex-col gap-1 rounded border border-tily-line p-2">
      <span className="text-[11px] text-tily-muted" data-tip="Les modèles du projet sont les fichiers Markdown de .tily/modeles dans le dépôt : un titre « # … », puis le brief ; « <!-- plan d’abord --> » coche Plan d’abord.">
        Modèle · ceux du projet (.tily/modeles) puis ceux de Tily
      </span>
      {error && <p className="px-1 text-[12px] text-tily-error">{error}</p>}
      {!error && !templates && <p className="px-1 text-[12px] text-tily-muted">Lecture des modèles…</p>}
      <ul className="max-h-[200px] overflow-y-auto">
        {templates?.map((template) => (
          <li key={template.id}>
            <button
              type="button"
              aria-pressed={chosen === template.id}
              data-template={template.id}
              className={`flex w-full cursor-pointer items-baseline gap-2 rounded px-2 py-[5px] text-left text-[12px] ${chosen === template.id ? 'bg-tily-green-soft text-tily-ink' : 'text-tily-ink-soft hover:bg-tily-green-hover'}`}
              onClick={() => pickTaskTemplate(template)}
            >
              <span className="min-w-0 flex-1 truncate">{template.title}</span>
              {template.planFirst && <span className="shrink-0 text-[10px] text-tily-muted">plan d’abord</span>}
              <span className="shrink-0 rounded-full bg-tily-paper px-[6px] text-[10px] text-tily-muted">{template.source}</span>
            </button>
          </li>
        ))}
      </ul>
    </div>
  )
}
