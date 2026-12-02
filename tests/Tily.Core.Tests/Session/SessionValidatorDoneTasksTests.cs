using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Session;

public sealed class SessionValidatorDoneTasksTests
{
    [Fact]
    public void Validate_WhenDoneTasksHaveInvalidFields_ThenCleanedAndInvalidDropped()
    {
        var session = SessionFactory.Initial();
        session.DoneTasks =
        [
            new DoneTaskModel { Id = "t1", Title = "Pagination", Brief = "Paginer.", Branch = "feat/pagination", Repository = @"D:\dépôts\client", Conversation = "pas-un-guid", MergeRequestUrl = "javascript:alert(1)", MergeRequest = new string('!', 60), Issue = -3, Steps = 99, StepsDone = 120 },
            new DoneTaskModel { Id = "t2", Title = " ", Brief = "x", Branch = "b", Repository = "r" },
            new DoneTaskModel { Id = "t3", Title = "Export", Brief = "Exporter.", Branch = "feat/export", Repository = @"D:\dépôts\client", Conversation = "0b6f5c1e-2d4a-4f7e-9a51-3c2d1e0f9a8b", MergeRequestUrl = "https://github.com/equipe/client/pull/58", MergeRequest = "#58", Merged = true }
        ];

        SessionValidator.Validate(session);

        var first = session.DoneTasks[0];
        Assert.Equal("t1,t3", string.Join(",", session.DoneTasks.Select(task => task.Id)));
        Assert.Equal(((string?)null, (string?)null, (string?)null, (int?)null, 30, 30), (first.Conversation, first.MergeRequestUrl, first.MergeRequest, first.Issue, first.Steps, first.StepsDone));
        Assert.Equal(("0b6f5c1e-2d4a-4f7e-9a51-3c2d1e0f9a8b", "https://github.com/equipe/client/pull/58", "#58"), (session.DoneTasks[1].Conversation, session.DoneTasks[1].MergeRequestUrl, session.DoneTasks[1].MergeRequest));
    }

    [Fact]
    public void Validate_WhenMoreThanMaxDoneTasks_ThenFirstKept()
    {
        var session = SessionFactory.Initial();
        session.DoneTasks = Enumerable.Range(1, SessionLimits.MaxDoneTasks + 5).Select(index => new DoneTaskModel { Id = $"t{index}", Title = $"Tâche {index}", Brief = "", Branch = "b", Repository = "r" }).ToList();

        SessionValidator.Validate(session);

        Assert.Equal((SessionLimits.MaxDoneTasks, "t1"), (session.DoneTasks.Count, session.DoneTasks[0].Id));
    }
}
