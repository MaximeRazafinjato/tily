using System.Text.Json.Nodes;
using Tily.Core.Session;

namespace Tily.Core.Mcp;

public static class ClaudeCli
{
    public const string FileName = "claude-mcp.json";

    private static string? _mcpConfig;

    public static string? McpConfig => _mcpConfig;

    public static void UseOwnServer(string dataDirectory, string executablePath)
    {
        if (!File.Exists(executablePath))
        {
            _mcpConfig = null;
            return;
        }

        _mcpConfig = WriteConfig(dataDirectory, executablePath);
    }

    public static string WriteConfig(string dataDirectory, string executablePath)
    {
        var path = Path.Combine(dataDirectory, FileName);
        var server = new JsonObject { ["type"] = "stdio", ["command"] = executablePath, ["args"] = new JsonArray(), ["env"] = new JsonObject() };
        var root = new JsonObject { ["mcpServers"] = new JsonObject { [ClaudeMcpInstaller.ServerName] = server } };
        Directory.CreateDirectory(dataDirectory);
        AtomicFile.Write(path, root.ToJsonString());
        return path;
    }

    public static string WithTily(string command) => WithServer(command, _mcpConfig);

    public static string WithServer(string command, string? mcpConfig) =>
        mcpConfig is null ? command : $"{command} --mcp-config '{mcpConfig.Replace("'", "''", StringComparison.Ordinal)}'";
}
