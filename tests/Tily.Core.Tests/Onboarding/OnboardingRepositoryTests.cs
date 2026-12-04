using Tily.Core.Onboarding;
using Xunit;

namespace Tily.Core.Tests.Onboarding;

public sealed class OnboardingRepositoryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tily-onboarding-" + Guid.NewGuid().ToString("N"), "données");

    [Fact]
    public void MarkDone_WhenStepsMarkedInAnyOrderTwice_ThenKeptOnceInCatalogOrder()
    {
        var repository = new OnboardingRepository(_folder);

        repository.MarkDone("task");
        repository.MarkDone("project");
        var state = repository.MarkDone("task");

        Assert.Equal(["project", "task"], state.Done);
    }

    [Fact]
    public void Load_WhenFileWritten_ThenReadAgainWithHiddenAndWizard()
    {
        var repository = new OnboardingRepository(_folder);
        repository.MarkDone("show");
        repository.Hide(true);
        repository.FinishWizard(new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc));

        var state = new OnboardingRepository(_folder).Load();

        Assert.Equal(("show", true, new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc)), (string.Join(",", state.Done), state.Hidden, state.WizardDoneUtc));
    }

    [Fact]
    public void MarkDone_WhenStepUnknown_ThenRefusedInFrench()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new OnboardingRepository(_folder).MarkDone("hack"));

        Assert.StartsWith("Geste inconnu", exception.Message);
    }

    [Fact]
    public void Load_WhenFileHasUnknownStepsOrIsUnreadable_ThenSafeState()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, OnboardingRepository.FileName), "{\"done\":[\"review\",\"inconnu\"]}");
        var known = new OnboardingRepository(_folder).Load();
        File.WriteAllText(Path.Combine(_folder, OnboardingRepository.FileName), "{ illisible");

        var unreadable = new OnboardingRepository(_folder).Load();

        Assert.Equal(("review", 0), (string.Join(",", known.Done), unreadable.Done.Count));
    }

    public void Dispose()
    {
        var root = Path.GetDirectoryName(_folder)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }
}
