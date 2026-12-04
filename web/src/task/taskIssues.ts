import { askForge } from '../bridge/askForge'
import { bridge } from '../bridge/bridge'
import type { ForgeIssue, ForgeIssueList } from '../bridge/forgeMessages'
import { clampText, taskBranch, TASK_BRIEF_MAX, TASK_TITLE_MAX } from '../model/tasks'
import { StatusLevel, useHostStore } from '../store/hostStore'
import { useTaskStore } from '../store/taskStore'

export const loadTaskIssues = (repository: string, mine: boolean, search: string): Promise<ForgeIssueList> =>
  askForge<{ list: ForgeIssueList }>('forge.issues', (request) => bridge.send({ type: 'forge.issues', request, path: repository, enabled: mine, body: search.trim() || undefined })).then(
    (reply) => reply.list,
  )

export const briefOfIssue = (issue: ForgeIssue): string => {
  const link = `Issue #${issue.number} : ${issue.url}`
  return [clampText(issue.body.trim(), TASK_BRIEF_MAX - link.length - 2), link].filter(Boolean).join('\n\n')
}

export const pickTaskIssue = (issue: ForgeIssue): void => {
  const { draft, changeDraft } = useTaskStore.getState()
  if (draft) {
    changeDraft({ title: clampText(issue.title, TASK_TITLE_MAX), brief: briefOfIssue(issue), issue: issue.number, template: null, ...(draft.branchEdited ? {} : { branch: taskBranch(draft.team?.config.tasks.branch, issue.title, issue.number) }) })
  }
}

export const closeTaskIssue = (path: string, issue: number): Promise<void> =>
  askForge('forge.issueClosed', (request) => bridge.send({ type: 'forge.closeIssue', request, path, number: issue })).then(
    () => useHostStore.getState().setStatus(`Issue #${issue} close.`),
    (failure: Error) => useHostStore.getState().setStatus(`Issue #${issue} non close : ${failure.message}`, StatusLevel.Error),
  )
