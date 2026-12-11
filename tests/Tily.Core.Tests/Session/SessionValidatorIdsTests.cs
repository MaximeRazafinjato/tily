using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Session;

public sealed class SessionValidatorIdsTests
{
    [Theory]
    [InlineData("pane\0GIT_CONFIG_COUNT=1")]
    [InlineData("..\\..\\..\\..\\.claude")]
    public void Validate_WhenPaneIdForbidden_ThenFails(string paneId)
    {
        var session = SessionFactory.Initial();
        var tab = session.Workspaces[0].Tabs[0];
        tab.Tree.Pane!.Id = paneId;
        tab.Active = paneId;

        var result = SessionValidator.Validate(session);

        Assert.Equal("Pane invalide.", result.Error);
    }

    [Fact]
    public void Validate_WhenTabIdForbidden_ThenFails()
    {
        var session = SessionFactory.Initial();
        var workspace = session.Workspaces[0];
        workspace.Tabs[0].Id = "..\\onglet";
        workspace.Active = "..\\onglet";

        var result = SessionValidator.Validate(session);

        Assert.Equal("Onglet invalide.", result.Error);
    }

    [Fact]
    public void Validate_WhenWorkspaceIdForbidden_ThenFails()
    {
        var session = SessionFactory.Initial();
        session.Workspaces[0].Id = "espace\0";
        session.Active = "espace\0";

        var result = SessionValidator.Validate(session);

        Assert.Equal("Workspace invalide.", result.Error);
    }

    [Fact]
    public void Validate_WhenTwoOpenPanesShareId_ThenFails()
    {
        var session = SessionFactory.Initial();
        var other = SessionFactory.Workspace("Autre", "C:\\", "powershell");
        var sharedId = session.Workspaces[0].Tabs[0].Tree.Pane!.Id;
        other.Tabs[0].Tree.Pane!.Id = sharedId;
        other.Tabs[0].Active = sharedId;
        session.Workspaces.Add(other);

        var result = SessionValidator.Validate(session);

        Assert.Equal("Identifiant en double dans la session.", result.Error);
    }

    [Fact]
    public void Validate_WhenTwoPanesIdsDifferOnlyByCase_ThenFails()
    {
        var session = SessionFactory.Initial();
        var other = SessionFactory.Workspace("Autre", "C:\\", "powershell");
        var sharedId = session.Workspaces[0].Tabs[0].Tree.Pane!.Id;
        other.Tabs[0].Tree.Pane!.Id = sharedId.ToUpperInvariant();
        other.Tabs[0].Active = sharedId.ToUpperInvariant();
        session.Workspaces.Add(other);

        var result = SessionValidator.Validate(session);

        Assert.Equal("Identifiant en double dans la session.", result.Error);
    }

    [Fact]
    public void Validate_WhenTabSharesWorkspaceId_ThenFails()
    {
        var session = SessionFactory.Initial();
        var workspace = session.Workspaces[0];
        workspace.Tabs[0].Id = workspace.Id;
        workspace.Active = workspace.Id;

        var result = SessionValidator.Validate(session);

        Assert.Equal("Identifiant en double dans la session.", result.Error);
    }

    [Fact]
    public void Validate_WhenGroupIdsDifferOnlyByCase_ThenFails()
    {
        var session = SessionFactory.Initial();
        var other = SessionFactory.Workspace("Autre", "C:\\", "powershell");
        session.Workspaces.Add(other);
        session.Groups.Add(new WorkspaceGroupModel { Id = "equipe", Name = "Équipe" });
        session.Groups.Add(new WorkspaceGroupModel { Id = "EQUIPE", Name = "Autre équipe" });
        session.Workspaces[0].Group = "equipe";
        other.Group = "EQUIPE";

        var result = SessionValidator.Validate(session);

        Assert.Equal("Groupe de workspaces en double.", result.Error);
    }

    [Fact]
    public void Validate_WhenGroupSharesPaneIdWithOtherCase_ThenFails()
    {
        var session = SessionFactory.Initial();
        var workspace = session.Workspaces[0];
        var groupId = workspace.Tabs[0].Tree.Pane!.Id.ToUpperInvariant();
        session.Groups.Add(new WorkspaceGroupModel { Id = groupId, Name = "Équipe" });
        workspace.Group = groupId;

        var result = SessionValidator.Validate(session);

        Assert.Equal("Identifiant en double dans la session.", result.Error);
    }

    [Fact]
    public void Validate_WhenGroupSharesTabIdWithOtherCase_ThenFails()
    {
        var session = SessionFactory.Initial();
        var workspace = session.Workspaces[0];
        var groupId = workspace.Tabs[0].Id.ToUpperInvariant();
        session.Groups.Add(new WorkspaceGroupModel { Id = groupId, Name = "Équipe" });
        workspace.Group = groupId;

        var result = SessionValidator.Validate(session);

        Assert.Equal("Identifiant en double dans la session.", result.Error);
    }

    [Fact]
    public void Validate_WhenGroupSharesWorkspaceIdWithOtherCase_ThenFails()
    {
        var session = SessionFactory.Initial();
        var workspace = session.Workspaces[0];
        var groupId = workspace.Id.ToUpperInvariant();
        session.Groups.Add(new WorkspaceGroupModel { Id = groupId, Name = "Équipe" });
        workspace.Group = groupId;

        var result = SessionValidator.Validate(session);

        Assert.Equal("Identifiant en double dans la session.", result.Error);
    }

    [Fact]
    public void Validate_WhenClosedTabTextKeyForbidden_ThenFails()
    {
        var session = SessionFactory.Initial();
        var closedTab = SessionFactory.Tab("C:\\", "powershell");
        session.Closed.Add(new ClosedTabModel
        {
            WorkspaceId = session.Active,
            WorkspaceName = "Général",
            Index = 0,
            Tab = closedTab,
            Text = new Dictionary<string, string> { ["..\\..\\victime"] = "texte" }
        });

        var result = SessionValidator.Validate(session);

        Assert.Equal("Onglet fermé invalide.", result.Error);
    }
}
