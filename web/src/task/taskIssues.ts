import { askForge } from '../bridge/askForge'
import { bridge } from '../bridge/bridge'
import type { ForgeIssue, ForgeIssueList } from '../bridge/forgeMessages'
import { branchOfIssue } from '../model/tasks'
import { useTaskStore } from '../store/taskStore'

export const loadTaskIssues = (repository: string, mine: boolean, search: string): Promise<ForgeIssueList> =>
  askForge<{ list: ForgeIssueList }>('forge.issues', (request) => bridge.send({ type: 'forge.issues', request, path: repository, enabled: mine, body: search.trim() || undefined })).then(
    (reply) => reply.list,
  )

export const briefOfIssue = (issue: ForgeIssue): string => [issue.body.trim(), `Issue #${issue.number} : ${issue.url}`].filter(Boolean).join('\n\n')

export const pickTaskIssue = (issue: ForgeIssue): void => {
  const { draft, changeDraft } = useTaskStore.getState()
  if (draft) {
    changeDraft({ title: issue.title, brief: briefOfIssue(issue), issue: issue.number, template: null, ...(draft.branchEdited ? {} : { branch: branchOfIssue(issue.number, issue.title) }) })
  }
}
