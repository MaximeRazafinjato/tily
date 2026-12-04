using System.Text.Json;
using Tily.Core.Mcp;
using Xunit;

namespace Tily.Core.Tests.Mcp;

public sealed class ClaudeCliTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tily-claude-cli-" + Guid.NewGuid().ToString("N"), "données d’été");

    [Fact]
    public void WithServer_WhenConfigKnown_ThenAppendedInDoubleQuotesReadByEveryShell()
    {
        var command = ClaudeCli.WithServer("claude 'Corrige le bug'", @"C:\Users\O'Neil\Mes données\claude-mcp.json");

        Assert.Equal(@"claude 'Corrige le bug' --mcp-config ""C:\Users\O'Neil\Mes données\claude-mcp.json""", command);
    }

    [Theory]
    [InlineData(@"C:\Users\a$b\claude-mcp.json")]
    [InlineData(@"C:\Users\“ab”\claude-mcp.json")]
    [InlineData(@"C:\Users\100%\claude-mcp.json")]
    public void WithServer_WhenPathUnsafeInQuotes_ThenOptionLeftOut(string path)
    {
        Assert.Equal("claude", ClaudeCli.WithServer("claude", path));
    }

    [Fact]
    public void WithServer_WhenNoConfig_ThenCommandUnchanged()
    {
        Assert.Equal("claude --resume 1", ClaudeCli.WithServer("claude --resume 1", null));
    }

    [Fact]
    public void ConfigFile_WhenWritten_ThenDeclaresTilyServerWithThisExecutable()
    {
        var executable = Path.Combine(_folder, "tily-mcp.exe");
        Directory.CreateDirectory(_folder);
        File.WriteAllText(executable, string.Empty);

        var path = ClaudeCli.WriteConfig(_folder, executable);

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var server = document.RootElement.GetProperty("mcpServers").GetProperty("tily");
        Assert.Equal(("stdio", executable), (server.GetProperty("type").GetString(), server.GetProperty("command").GetString()));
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
