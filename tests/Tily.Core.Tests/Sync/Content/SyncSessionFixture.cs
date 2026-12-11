using System.Text;
using Tily.Core.Session;
using Tily.Core.Sync.Content;

namespace Tily.Core.Tests.Sync.Content;

internal static class SyncSessionFixture
{
    public const string Home = @"C:\Users\test";
    public const string Root = @"D:\Code";
    public const string ProjectPath = @"D:\Code\tily";

    public static readonly SyncPathContextModel Paths = new(
        Home,
        [Root],
        [],
        [@"D:\Code\tmp"],
        drive => drive is @"C:\" or @"D:\",
        _ => true);

    public static string Json(
        string paneId = "w0t0p0",
        string workspaceName = "Client A",
        string path = "null",
        string root = "",
        string workspace = "",
        string tab = "",
        string pane = "",
        string color = "null") => $$"""
        { "format": 1, "active": "w0"{{root}},
          "groups": [ { "id": "g0", "name": "Équipe", "color": null, "collapsed": false } ],
          "workspaces": [ { "id": "w0", "name": {{Quote(workspaceName)}}, "group": "g0", "color": {{color}}, "active": "w0t0"{{workspace}},
            "tabs": [ { "id": "w0t0", "name": "Code", "manual": true, "color": null, "active": {{Quote(paneId)}}{{tab}},
              "tree": { "axis": "x", "ratio": 0.5,
                        "a": { "pane": { "id": {{Quote(paneId)}}, "path": {{path}}, "browser": false{{pane}} } },
                        "b": { "pane": { "id": "w0t0p1", "path": null, "browser": true } } } },
              { "id": "w0t1", "name": "Site", "manual": false, "color": null, "active": "w0t1p0",
                "tree": { "pane": { "id": "w0t1p0", "path": null, "browser": true } } } ] } ] }
        """;

    public static SyncSessionPayloadModel Payload(string json) => SyncJson.Read<SyncSessionPayloadModel>(Encoding.UTF8.GetBytes(json));

    public static SyncSessionImportModel Import(string json, SyncReceivedExtrasModel? extras = null, SessionModel? local = null, IReadOnlyCollection<string>? acceptedUrls = null) =>
        SyncSessionCodec.Import(Payload(json), extras ?? SyncReceivedExtrasModel.None, local, Paths, acceptedUrls ?? []);

    public static IEnumerable<PaneModel> PanesOf(SessionModel session) =>
        session.Workspaces.SelectMany(workspace => workspace.Tabs).SelectMany(tab => SplitTree.Panes(tab.Tree));

    public static SessionModel Local()
    {
        var terminal = new PaneModel { Id = "local-pane", Path = ProjectPath, Shell = "cmd" };
        var browser = new PaneModel { Id = "local-browser", Path = Home, Shell = "powershell", Kind = SessionLimits.BrowserPaneKind, Url = "https://docs.example.com/guide?token=x" };
        var codeTab = new TabModel { Id = "local-tab", Name = "Code", Manual = true, Active = terminal.Id, Owner = "claude", Tree = new SplitNodeModel { Pane = terminal } };
        var siteTab = new TabModel { Id = "local-site", Name = "Titre de la page", Manual = false, Active = browser.Id, Tree = new SplitNodeModel { Pane = browser } };
        var workspace = new WorkspaceModel { Id = "local-ws", Name = "Client A", Tabs = [codeTab, siteTab], Active = codeTab.Id, Note = "note locale", Group = "local-group" };
        return new SessionModel
        {
            Workspaces = [workspace],
            Groups = [new WorkspaceGroupModel { Id = "local-group", Name = "Équipe" }],
            Active = workspace.Id,
            Sidebar = 300,
            Favorites = ["favori"]
        };
    }

    public static SyncNodePayloadModel Tree(int panes, ref int next, string prefix, int browsers = 0)
    {
        if (panes == 1)
        {
            var index = next++;
            return new SyncNodePayloadModel { Pane = new SyncPanePayloadModel { Id = $"{prefix}p{index}", Path = null, Browser = index < browsers } };
        }

        var first = Tree(panes / 2, ref next, prefix, browsers);
        var second = Tree(panes - (panes / 2), ref next, prefix, browsers);
        return new SyncNodePayloadModel { Axis = "x", Ratio = 0.5, A = first, B = second };
    }

    public static SyncSessionPayloadModel Sized(int tabs, int panesPerTab, int browsers = 0)
    {
        var tabModels = Enumerable.Range(0, tabs).Select(index =>
        {
            var next = 0;
            var prefix = $"w0t{index}";
            return new SyncTabPayloadModel { Id = prefix, Name = "Onglet", Manual = true, Color = null, Active = $"{prefix}p0", Tree = Tree(panesPerTab, ref next, prefix, index == 0 ? browsers : 0) };
        }).ToList();
        return new SyncSessionPayloadModel
        {
            Format = 1,
            Active = "w0",
            Groups = [],
            Workspaces = [new SyncWorkspacePayloadModel { Id = "w0", Name = "Grand", Group = null, Color = null, Active = "w0t0", Tabs = tabModels }]
        };
    }

    private static string Quote(string value) => System.Text.Json.JsonSerializer.Serialize(value);
}
