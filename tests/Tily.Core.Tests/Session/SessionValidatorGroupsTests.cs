using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Session;

public sealed class SessionValidatorGroupsTests
{
    private static SessionModel SessionWith(params string?[] groups)
    {
        var session = new SessionModel();
        foreach (var group in groups)
        {
            var workspace = SessionFactory.Workspace("ws", "C:\\", "powershell");
            workspace.Group = group;
            session.Workspaces.Add(workspace);
        }

        session.Active = session.Workspaces[0].Id;
        session.Groups = groups.OfType<string>().Distinct().Select(id => new WorkspaceGroupModel { Id = id, Name = id }).ToList();
        return session;
    }

    [Fact]
    public void Validate_WhenGroupMembersFollowEachOther_ThenIsValid()
    {
        var session = SessionWith(null, "client", "client", null, "perso");

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_WhenGroupMembersAreSeparated_ThenFails()
    {
        var session = SessionWith("client", null, "client");

        var result = SessionValidator.Validate(session);

        Assert.Equal("Les workspaces d’un groupe doivent se suivre.", result.Error);
    }

    [Fact]
    public void Validate_WhenWorkspaceRefersToUnknownGroup_ThenDropsTheGroupWithoutFailing()
    {
        var session = SessionWith("client");
        session.Groups.Clear();

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Null(session.Workspaces[0].Group);
    }

    [Fact]
    public void Validate_WhenGroupHasNoWorkspace_ThenRemovesIt()
    {
        var session = SessionWith("client");
        session.Groups.Add(new WorkspaceGroupModel { Id = "vide", Name = "Vide" });

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Equal(["client"], session.Groups.Select(group => group.Id));
    }

    [Fact]
    public void Validate_WhenGroupIdIsDuplicated_ThenFails()
    {
        var session = SessionWith("client");
        session.Groups.Add(new WorkspaceGroupModel { Id = "client", Name = "Autre" });

        var result = SessionValidator.Validate(session);

        Assert.Equal("Groupe de workspaces en double.", result.Error);
    }

    [Fact]
    public void Validate_WhenGroupIdIsEmpty_ThenFails()
    {
        var session = SessionWith("client");
        session.Groups.Add(new WorkspaceGroupModel { Id = string.Empty, Name = "Sans identifiant" });

        var result = SessionValidator.Validate(session);

        Assert.Equal("Groupe de workspaces invalide.", result.Error);
    }

    [Fact]
    public void Validate_WhenGroupNoteIsTooLong_ThenFails()
    {
        var session = SessionWith("client");
        session.Groups[0].Note = new string('x', SessionLimits.MaxNoteChars + 1);

        var result = SessionValidator.Validate(session);

        Assert.Equal("Note du groupe trop longue.", result.Error);
    }

    [Fact]
    public void Validate_WhenGroupColorIsInvalid_ThenClearsIt()
    {
        var session = SessionWith("client");
        session.Groups[0].Color = "pas une couleur";

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Null(session.Groups[0].Color);
    }

    [Fact]
    public void Validate_WhenClosedTabGroupIsEmpty_ThenClearsIt()
    {
        var session = SessionWith("client");
        session.Closed.Add(new ClosedTabModel { WorkspaceId = "ferme", WorkspaceName = "Fermé", Tab = SessionFactory.Tab("C:\\", "powershell"), WorkspaceGroup = string.Empty });

        var result = SessionValidator.Validate(session);

        Assert.True(result.IsValid);
        Assert.Null(session.Closed[0].WorkspaceGroup);
    }
}
