import { forgetClaudeSession, resumeClaudeIn } from '../claude/claudeSessions'
import { missionContaining } from '../model/missions'
import type { Pane } from '../model/session'
import { useAgentStore } from '../store/agentStore'
import { useSessionStore } from '../store/sessionStore'

interface ResumeClaudeButtonProps {
  pane: Pane
}

export function ResumeClaudeButton({ pane }: ResumeClaudeButtonProps) {
  const running = useAgentStore((state) => state.agents[pane.id] !== undefined)
  const inMission = useSessionStore((state) => (state.session ? missionContaining(state.session.workspaces, pane.id) !== undefined : false))
  const conversed = useSessionStore((state) => state.session?.workspaces.some((workspace) => workspace.task?.chatPane === pane.id) ?? false)
  if (!pane.claudeSession || running || inMission || conversed || pane.chat) {
    return null
  }
  const handleResume = () => void resumeClaudeIn(pane)
  const handleForget = () => forgetClaudeSession(pane.id)
  return (
    <span data-resume-claude="" className="flex shrink-0 items-center overflow-hidden rounded border border-tily-green/60">
      <button type="button" className="cursor-pointer px-[6px] text-[11px] text-tily-green hover:bg-tily-green-soft" data-tip="Claude Code tournait ici quand Tily s’est fermé : le relancer sur sa conversation (claude --resume)" onClick={handleResume}>
        Reprendre Claude
      </button>
      <button type="button" className="cursor-pointer border-l border-tily-green/60 px-[5px] text-[11px] text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink" aria-label="Oublier cette conversation" data-tip="Oublier cette conversation" onClick={handleForget}>
        ×
      </button>
    </span>
  )
}
