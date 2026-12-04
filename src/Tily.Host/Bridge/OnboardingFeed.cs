using Tily.Core.Onboarding;
using Tily.Core.Stats;

namespace Tily.Host.Bridge;

public sealed class OnboardingFeed(string dataDirectory, StatsFeed stats, Action<object> broadcast)
{
    private readonly OnboardingRepository _repository = new(dataDirectory);

    public OnboardingStateModel Snapshot() => _repository.Load();

    public void Handle(BridgeCommandModel command)
    {
        var state = command.Type switch
        {
            "onboarding.mark" => _repository.MarkDone(command.Name ?? string.Empty),
            "onboarding.hide" => _repository.Hide(command.Enabled),
            "onboarding.wizardDone" => _repository.FinishWizard(DateTime.UtcNow),
            _ => throw new InvalidOperationException($"Commande inconnue : {command.Type}")
        };
        stats.RaiseTo(StatKind.FirstSteps, state.Done.Count);
        broadcast(new { type = "onboarding.state", state });
    }
}
