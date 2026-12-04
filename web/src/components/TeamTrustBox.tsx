import type { TeamConfigRead } from '../task/teamConfig'

interface TeamTrustBoxProps {
  team: TeamConfigRead
  onDecline: () => void
  onTrust: () => void
}

const BUTTON = 'cursor-pointer rounded border px-3 py-1.5 text-[12px]'
const PRIMARY = `${BUTTON} border-tily-green text-tily-green-deep hover:bg-tily-green-soft`
const SECONDARY = `${BUTTON} border-tily-line text-tily-ink hover:bg-tily-green-hover`

export function TeamTrustBox({ team, onDecline, onTrust }: TeamTrustBoxProps) {
  return (
    <div data-team-trust="" className="rounded border border-tily-warning/60 bg-tily-paper px-3 py-2 text-[12px] text-tily-ink-soft">
      <p>Ce projet partage des commandes, lancées dans le worktree à sa création :</p>
      <ul className="my-1 font-mono text-[11px] text-tily-ink">
        {team.commands.map((command) => (
          <li key={command}>{command}</li>
        ))}
      </ul>
      <div className="flex items-center gap-2">
        <span className="flex-1 text-[11px] text-tily-muted">Redemandé si ces commandes changent.</span>
        <button type="button" className={SECONDARY} onClick={onDecline}>
          Pas maintenant
        </button>
        <button type="button" className={PRIMARY} onClick={onTrust}>
          Faire confiance
        </button>
      </div>
    </div>
  )
}
