import { hideOnboarding, ONBOARDING_STEPS, OnboardingStep, toggleOnboardingFold, useOnboardingStore } from '../onboarding/onboardingActions'
import { runOnboardingGesture } from '../onboarding/onboardingGestures'

const STEP_LABELS: Record<OnboardingStep, { label: string; tip: string }> = {
  [OnboardingStep.Project]: { label: 'Ouvrir un projet', tip: 'Choisir un projet du dossier des projets' },
  [OnboardingStep.Claude]: { label: 'Lancer Claude dans un pane', tip: 'Tape « claude » dans le pane actif ; Tily suit ensuite son état' },
  [OnboardingStep.Task]: { label: 'Confier une tâche', tip: 'Un worktree, un workspace et un Claude briefé, en un dialogue' },
  [OnboardingStep.Show]: { label: 'Montrer un élément à Claude', tip: 'Une sélection, une erreur, un élément de page ou une capture, dans « Envoyer à Claude »' },
  [OnboardingStep.Review]: { label: 'Relire une tâche', tip: 'La revue de la branche du pane actif : fichiers vus, remarques' },
}

const ACTION = 'shrink-0 cursor-pointer rounded px-[6px] text-[11px] text-tily-muted hover:bg-tily-green-hover hover:text-tily-ink'

const handleHide = () => hideOnboarding(true)

export function StartGuide() {
  const state = useOnboardingStore((store) => store.state)
  const folded = useOnboardingStore((store) => store.folded)
  if (!state || state.hidden) {
    return null
  }
  const count = state.done.length
  const finished = count === ONBOARDING_STEPS.length
  return (
    <div data-start-guide={count} className="mx-[14px] mt-[10px] rounded-md border border-tily-line px-[10px] py-[8px]">
      <div className="flex items-center gap-2">
        <button type="button" className="flex flex-1 cursor-pointer items-center gap-2 text-left text-[12px] font-semibold text-tily-ink" aria-expanded={!folded} onClick={toggleOnboardingFold}>
          <span className="text-tily-muted">{folded ? '▸' : '▾'}</span>
          Bien démarrer {count}/{ONBOARDING_STEPS.length}
          {finished && <span className="font-normal text-tily-green-deep">· succès « Premiers pas » débloqué</span>}
        </button>
        <button type="button" className={ACTION} data-tip="Masquer « Bien démarrer »" onClick={handleHide}>
          Masquer
        </button>
      </div>
      {!folded && (
        <ul className="mt-[6px] flex flex-col gap-[2px]">
          {ONBOARDING_STEPS.map((step) => {
            const done = state.done.includes(step)
            return (
              <li key={step} data-start-step={step} data-done={done ? '' : undefined} className="flex items-center gap-2 text-[12px]">
                <span className={`w-[14px] text-center ${done ? 'text-tily-green-deep' : 'text-tily-muted'}`}>{done ? '✓' : '○'}</span>
                {done ? (
                  <span className="text-tily-muted line-through">{STEP_LABELS[step].label}</span>
                ) : (
                  <button type="button" className="cursor-pointer text-left text-tily-ink hover:underline" data-tip={STEP_LABELS[step].tip} onClick={() => runOnboardingGesture(step)}>
                    {STEP_LABELS[step].label}
                  </button>
                )}
              </li>
            )
          })}
          {!finished && <li className="mt-[4px] text-[11px] text-tily-muted">Cochés en les faisant. À la clé : le succès « Premiers pas » et le casque de chantier pour vos compagnons.</li>}
        </ul>
      )}
    </div>
  )
}
