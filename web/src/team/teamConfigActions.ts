import { create } from 'zustand'
import { bridge } from '../bridge/bridge'
import { listenReplies, newAgentRequest } from '../bridge/requestListeners'
import { useHostStore } from '../store/hostStore'
import { activeTaskFolder, repositoryOf } from '../task/taskActions'
import { loadTeamConfig, type TeamConfig } from '../task/teamConfig'

export enum TeamSection {
  Tasks = 'tasks',
  Worktrees = 'worktrees',
  Startup = 'startup',
  Review = 'review',
}

export interface TeamStartupTab {
  name: string
  command?: string | null
  url?: string | null
}

interface TeamDialogState {
  open: boolean
  repository: string
  section: TeamSection
  config: TeamConfig | null
  instructions: string
  error: string | null
  readError: string | null
  saving: boolean
}

const EMPTY_CONFIG: TeamConfig = { tasks: { reviewers: [] }, worktrees: { afterCreate: [] }, startup: { tabs: [] } }
const SAVE_TIMEOUT_MS = 15_000

export const useTeamDialogStore = create<TeamDialogState>()(() => ({ open: false, repository: '', section: TeamSection.Tasks, config: null, instructions: '', error: null, readError: null, saving: false }))

export const openTeamConfig = (): void => {
  const folder = activeTaskFolder()
  if (!folder) {
    useHostStore.getState().setStatus('Aucun pane actif : ouvrez un terminal dans le dépôt à configurer.')
    return
  }
  useTeamDialogStore.setState({ open: true, repository: '', section: TeamSection.Tasks, config: null, instructions: '', error: null, readError: null, saving: false })
  void repositoryOf(folder)
    .then(async ({ repository }) => {
      const team = await loadTeamConfig(repository)
      useTeamDialogStore.setState({ repository, config: team.config ?? EMPTY_CONFIG, instructions: team.reviewerInstructions ?? '', readError: team.error ?? null })
    })
    .catch((error: Error) => useTeamDialogStore.setState({ config: EMPTY_CONFIG, error: error.message }))
}

export const closeTeamConfig = (): void => useTeamDialogStore.setState({ open: false })

export const selectTeamSection = (section: TeamSection): void => useTeamDialogStore.setState({ section })

export const changeTeamConfig = (change: (config: TeamConfig) => TeamConfig): void =>
  useTeamDialogStore.setState((state) => (state.config ? { config: change(state.config), error: null } : {}))

export const changeReviewerInstructions = (instructions: string): void => useTeamDialogStore.setState({ instructions })

export const saveTeamConfig = (): void => {
  const { repository, config, instructions, saving, readError } = useTeamDialogStore.getState()
  if (!repository || !config || saving || readError) {
    return
  }
  useTeamDialogStore.setState({ saving: true, error: null })
  const request = newAgentRequest()
  const timer = setTimeout(() => {
    stop()
    useTeamDialogStore.setState({ saving: false, error: 'Tily n’a pas enregistré la configuration à temps.' })
  }, SAVE_TIMEOUT_MS)
  const stop = listenReplies(request, (type, message) => {
    if (type !== 'team.saved') {
      return
    }
    clearTimeout(timer)
    stop()
    const { error } = message as { error?: string }
    if (error) {
      useTeamDialogStore.setState({ saving: false, error })
      return
    }
    useTeamDialogStore.setState({ saving: false, open: false })
    useHostStore.getState().setStatus('Configuration d’équipe enregistrée dans .tily/equipe.json : partagée avec l’équipe après commit.')
  })
  bridge.send({ type: 'team.save', request, path: repository, team: config, body: instructions })
}
