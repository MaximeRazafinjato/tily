using Tily.Core.Forge;
using Tily.Core.Onboarding;
using Xunit;

namespace Tily.Core.Tests.Onboarding;

public sealed class ToolDetectionTests
{
    [Fact]
    public void Detect_WhenSomeToolsOnPath_ThenEachReportedWithItsInstallHint()
    {
        var tools = ToolDetection.Detect("code -g", name => name is "git" or "code", kind => kind == ForgeKind.GitHub ? @"C:\gh.exe" : null, _ => false);

        Assert.Equal("git:True|claude:False|editor:True|gh:True|glab:False", string.Join("|", tools.Select(tool => $"{tool.Id}:{tool.Found}")));
    }

    [Fact]
    public void Detect_WhenEditorQuotedWithSpaces_ThenItsPathIsLookedUp()
    {
        var looked = new List<string>();

        ToolDetection.Detect(@"""C:\Program Files\Editeur\edit.exe"" -n", name => { looked.Add(name); return false; }, _ => null, _ => false);

        Assert.Contains(@"C:\Program Files\Editeur\edit.exe", looked);
    }
}
