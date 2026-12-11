using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Session;

public sealed class SessionValidatorNamesTests
{
    private const string Forged = "Cli\u202Eent\n A\u200B";
    private const string Cleaned = "Client A";

    [Fact]
    public void Validate_WhenWorkspaceNameHasInvisibleCharacters_ThenCleansIt()
    {
        var session = SessionFactory.Initial();
        session.Workspaces[0].Name = Forged;

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Equal(Cleaned, session.Workspaces[0].Name);
    }

    [Fact]
    public void Validate_WhenTabNameHasInvisibleCharacters_ThenCleansIt()
    {
        var session = SessionFactory.Initial();
        session.Workspaces[0].Tabs[0].Name = Forged;

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Equal(Cleaned, session.Workspaces[0].Tabs[0].Name);
    }

    [Fact]
    public void Validate_WhenGroupNameHasInvisibleCharacters_ThenCleansIt()
    {
        var session = SessionFactory.Initial();
        session.Groups.Add(new WorkspaceGroupModel { Id = "groupe", Name = Forged });
        session.Workspaces[0].Group = "groupe";

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Equal(Cleaned, session.Groups[0].Name);
    }

    [Fact]
    public void Validate_WhenClosedTabNamesHaveInvisibleCharacters_ThenCleansThem()
    {
        var session = SessionFactory.Initial();
        var closedTab = SessionFactory.Tab("C:\\", "powershell");
        closedTab.Name = Forged;
        session.Closed.Add(new ClosedTabModel { WorkspaceId = "ferme", WorkspaceName = Forged, Index = 0, Tab = closedTab });

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Equal([Cleaned, Cleaned], [session.Closed[0].WorkspaceName, session.Closed[0].Tab.Name]);
    }

    [Fact]
    public void Validate_WhenWorkspaceNameTooLong_ThenTruncatesItWithoutFailing()
    {
        var session = SessionFactory.Initial();
        session.Workspaces[0].Name = new string('a', SessionNames.MaxLength + 10);

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Equal(new string('a', SessionNames.MaxLength), session.Workspaces[0].Name);
    }
}
