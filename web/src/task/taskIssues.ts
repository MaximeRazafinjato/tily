import { bridge } from '../bridge/bridge'
import type { ForgeIssue, ForgeIssueList } from '../bridge/forgeMessages'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { branchOfIssue } from '../model/tasks'
import { useTaskStore } from '../store/taskStore'

const REPLY_TIMEOUT_MS = 30_000

export const loadTaskIssues = (repository: string, mine: boolean, search: string): Promise<ForgeIssueList> =>
  new Promise((resolve, reject) => {
    const request = newAgentRequest()
    const timer = setTimeout(() => {
      stop()
      reject(new Error('La forge n’a pas répondu à temps.'))
    }, REPLY_TIMEOUT_MS)
    const stop = listenReplies(request, (type, message) => {
      if (type !== 'forge.issues') {
        return
      }
      clearTimeout(timer)
      stop()
      const reply = message as { list?: ForgeIssueList; error?: string }
      if (reply.list) {
        resolve(reply.list)
      } else {
        reject(new Error(reply.error ?? 'Issues illisibles.'))
      }
    })
    bridge.send({ type: 'forge.issues', request, path: repository, enabled: mine, body: search.trim() || undefined })
  })

export const briefOfIssue = (issue: ForgeIssue): string => [issue.body.trim(), `Issue #${issue.number} : ${issue.url}`].filter(Boolean).join('\n\n')

export const pickTaskIssue = (issue: ForgeIssue): void => {
  const { draft, changeDraft } = useTaskStore.getState()
  if (draft) {
    changeDraft({ title: issue.title, brief: briefOfIssue(issue), issue: issue.number, ...(draft.branchEdited ? {} : { branch: branchOfIssue(issue.number, issue.title) }) })
  }
}
