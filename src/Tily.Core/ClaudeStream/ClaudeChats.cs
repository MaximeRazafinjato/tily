using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using Tily.Core.Agents;

namespace Tily.Core.ClaudeStream;

public sealed record ChatStartModel(string PaneId, string Directory, string PermissionMode, string? ResumeSession, string? McpConfig, string? FirstMessage, IReadOnlyList<string>? AllowedTools = null);

public sealed class ClaudeChats : IDisposable
{
    private static readonly UTF8Encoding Utf8 = new(false);
    private readonly ConcurrentDictionary<string, Chat> _chats = new(StringComparer.Ordinal);
    private readonly Func<string?> _locate;
    private readonly Action<string, ChatEventModel> _onEvent;
    private readonly Action<string, int> _onExit;

    public ClaudeChats(Action<string, ChatEventModel> onEvent, Action<string, int> onExit, Func<string?>? locate = null)
    {
        _onEvent = onEvent;
        _onExit = onExit;
        _locate = locate ?? LocateClaude;
    }

    private sealed record Chat(Process Process, DateTime StartedAtUtc);

    public bool IsRunning(string paneId) => _chats.ContainsKey(paneId);

    public void Start(ChatStartModel start)
    {
        if (_chats.ContainsKey(start.PaneId))
        {
            throw new InvalidOperationException("Une conversation tourne déjà pour cette tâche.");
        }

        if (!Directory.Exists(start.Directory))
        {
            throw new InvalidOperationException($"Dossier introuvable : {start.Directory}");
        }

        var executable = _locate() ?? throw new InvalidOperationException("Claude Code (claude) est introuvable : installez-le, puis relancez la tâche.");
        var arguments = ClaudeStreamInput.Arguments(start.PermissionMode, start.ResumeSession, start.McpConfig, start.AllowedTools);
        var info = executable.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)
            ? new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"))
            : new ProcessStartInfo(executable);
        if (executable.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase))
        {
            info.ArgumentList.Add("/d");
            info.ArgumentList.Add("/c");
            info.ArgumentList.Add(executable);
        }

        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.WorkingDirectory = start.Directory;
        info.UseShellExecute = false;
        info.CreateNoWindow = true;
        info.RedirectStandardInput = true;
        info.RedirectStandardOutput = true;
        info.RedirectStandardError = true;
        info.StandardInputEncoding = Utf8;
        info.StandardOutputEncoding = Utf8;
        info.StandardErrorEncoding = Utf8;
        info.Environment["TILY_PANE_ID"] = start.PaneId;
        info.Environment["TILY_CHAT"] = "1";

        var process = new Process { StartInfo = info, EnableRaisingEvents = true };
        var chat = new Chat(process, DateTime.UtcNow);
        process.OutputDataReceived += (_, line) =>
        {
            if (line.Data is { Length: > 0 } data)
            {
                foreach (var chatEvent in ClaudeStreamParser.Parse(data))
                {
                    _onEvent(start.PaneId, chatEvent);
                }
            }
        };
        process.ErrorDataReceived += (_, _) => { };
        process.Exited += (_, _) =>
        {
            if (_chats.TryRemove(KeyValuePair.Create(start.PaneId, chat)))
            {
                _onExit(start.PaneId, SafeExitCode(process));
            }
        };
        _chats[start.PaneId] = chat;
        try
        {
            process.Start();
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            _chats.TryRemove(KeyValuePair.Create(start.PaneId, chat));
            throw new InvalidOperationException($"Claude Code n’a pas pu démarrer : {exception.Message}");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!string.IsNullOrWhiteSpace(start.FirstMessage))
        {
            Write(start.PaneId, ClaudeStreamInput.UserMessage(start.FirstMessage));
        }
    }

    public void Write(string paneId, string line)
    {
        if (!_chats.TryGetValue(paneId, out var chat))
        {
            throw new InvalidOperationException("Cette conversation est terminée : relancez-la depuis la vue Tâche.");
        }

        lock (chat)
        {
            chat.Process.StandardInput.WriteLine(line);
            chat.Process.StandardInput.Flush();
        }
    }

    public void Stop(string paneId)
    {
        if (_chats.TryRemove(paneId, out var chat))
        {
            Kill(chat.Process);
        }
    }

    public IReadOnlyList<PaneProbeModel> Probes() =>
        _chats.Select(pair => new PaneProbeModel(pair.Key, pair.Value.StartedAtUtc, ["claude"], [SafeId(pair.Value.Process)])).ToList();

    public void Dispose()
    {
        foreach (var paneId in _chats.Keys.ToList())
        {
            Stop(paneId);
        }
    }

    public static string? LocateClaude()
    {
        var directories = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var directory in directories)
        {
            foreach (var name in new[] { "claude.exe", "claude.cmd" })
            {
                try
                {
                    var candidate = Path.Combine(directory.Trim('"'), name);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch (ArgumentException)
                {
                }
            }
        }

        return null;
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(true);
        }
        catch (InvalidOperationException)
        {
        }
    }

    private static int SafeExitCode(Process process)
    {
        try
        {
            return process.ExitCode;
        }
        catch (InvalidOperationException)
        {
            return -1;
        }
    }

    private static int SafeId(Process process)
    {
        try
        {
            return process.Id;
        }
        catch (InvalidOperationException)
        {
            return 0;
        }
    }
}
