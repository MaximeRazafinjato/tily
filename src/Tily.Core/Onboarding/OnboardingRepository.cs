using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Onboarding;

public sealed record OnboardingStateModel
{
    public IReadOnlyList<string> Done { get; init; } = [];

    public bool Hidden { get; init; }

    public DateTime? WizardDoneUtc { get; init; }
}

public sealed class OnboardingRepository
{
    public const string FileName = "onboarding.json";

    public static readonly IReadOnlyList<string> Steps = ["project", "claude", "task", "show", "review"];

    private static readonly object Sync = new();
    private readonly string _path;

    public OnboardingRepository(string dataDirectory) => _path = Path.Combine(dataDirectory, FileName);

    public OnboardingStateModel Load()
    {
        lock (Sync)
        {
            try
            {
                return File.Exists(_path) && JsonSerializer.Deserialize<OnboardingStateModel>(File.ReadAllText(_path), SessionRepository.JsonOptions) is { } state
                    ? Normalized(state)
                    : new OnboardingStateModel();
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                return new OnboardingStateModel();
            }
        }
    }

    public OnboardingStateModel MarkDone(string step)
    {
        if (!Steps.Contains(step))
        {
            throw new InvalidOperationException($"Geste inconnu : « {step} ».");
        }

        return Change(state => state.Done.Contains(step) ? state : state with { Done = [.. state.Done, step] });
    }

    public OnboardingStateModel Hide(bool hidden) => Change(state => state with { Hidden = hidden });

    public OnboardingStateModel FinishWizard(DateTime now) => Change(state => state with { WizardDoneUtc = now });

    private OnboardingStateModel Change(Func<OnboardingStateModel, OnboardingStateModel> change)
    {
        lock (Sync)
        {
            var before = Load();
            var after = Normalized(change(before));
            if (!after.Done.SequenceEqual(before.Done) || after.Hidden != before.Hidden || after.WizardDoneUtc != before.WizardDoneUtc)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                AtomicFile.Write(_path, JsonSerializer.Serialize(after, SessionRepository.JsonOptions));
            }

            return after;
        }
    }

    private static OnboardingStateModel Normalized(OnboardingStateModel state) =>
        state with { Done = Steps.Where(step => (state.Done ?? []).Contains(step)).ToList() };
}
