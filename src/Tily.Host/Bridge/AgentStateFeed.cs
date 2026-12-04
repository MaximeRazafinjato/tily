using System.ComponentModel;
using System.Text.Json;
using Tily.Core.Agents;
using Tily.Core.Session;
using Tily.Core.Terminal;

namespace Tily.Host.Bridge;

public sealed class AgentStateFeed : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ChangeDelay = TimeSpan.FromMilliseconds(150);

    private readonly TerminalManager _terminals;
    private readonly Func<IReadOnlyList<PaneProbeModel>> _extraProbes;
    private readonly Action<IReadOnlyList<PaneAgentModel>> _publish;
    private readonly Func<bool> _companionsShown;
    private readonly Action<IReadOnlyList<ShinyEncounterModel>> _encountered;
    private readonly Action<IReadOnlyList<PaneAgentModel>> _observed;
    private readonly AgentStateRepository _states;
    private readonly AgentMonitor _monitor;
    private readonly FileSystemWatcher _watcher;
    private readonly object _refreshLock = new();
    private Timer? _timer;
    private int _changePending;
    private bool _disposed;
    private string _lastPosted = string.Empty;

    public AgentStateFeed(string dataDirectory, TerminalManager terminals, Func<IReadOnlyList<PaneProbeModel>> extraProbes, Action<IReadOnlyList<PaneAgentModel>> publish, Func<bool> companionsShown, Action<IReadOnlyList<ShinyEncounterModel>> encountered, Action<IReadOnlyList<PaneAgentModel>> observed)
    {
        _observed = observed;
        _terminals = terminals;
        _extraProbes = extraProbes;
        _publish = publish;
        _companionsShown = companionsShown;
        _encountered = encountered;
        ShinyEncounters = new ShinyEncounterRepository(dataDirectory);
        _states = new AgentStateRepository(dataDirectory);
        _states.Clear();
        Directory.CreateDirectory(_states.Directory);
        _monitor = new AgentMonitor(_states, new ClaudeSessionRegistry(ClaudeSessionRegistry.DefaultDirectory()));
        Hooks = new ClaudeHooksInstaller(ScriptPath);
        _watcher = new FileSystemWatcher(_states.Directory, "*.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
        _watcher.Changed += HandleFileChanged;
        _watcher.Created += HandleFileChanged;
        _watcher.Deleted += HandleFileChanged;
        _watcher.EnableRaisingEvents = true;
    }

    public string ScriptPath { get; } = Path.Combine(AppContext.BaseDirectory, "hooks", "tily-agent-state.ps1");

    public string StateDirectory => _states.Directory;

    public ClaudeHooksInstaller Hooks { get; }

    public ShinyEncounterRepository ShinyEncounters { get; }

    public object Describe()
    {
        var status = Hooks.Status();
        return new { script = ScriptPath, stateDirectory = StateDirectory, settingsFile = status.SettingsFile, hooksInstalled = status.Installed };
    }

    public void Start()
    {
        try
        {
            if (!Hooks.RepointIfMissing())
            {
                Hooks.RefreshIfOutdated();
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
        }

        _timer = new Timer(_ => Refresh(), null, PollInterval, PollInterval);
    }

    public void Forget(string paneId) => _states.Delete(paneId);

    private void HandleFileChanged(object sender, FileSystemEventArgs args) => ScheduleSoon();

    private void ScheduleSoon()
    {
        if (Interlocked.Exchange(ref _changePending, 1) == 0)
        {
            _timer?.Change(ChangeDelay, PollInterval);
        }
    }

    private void Refresh()
    {
        if (!Monitor.TryEnter(_refreshLock))
        {
            ScheduleSoon();
            return;
        }

        try
        {
            Interlocked.Exchange(ref _changePending, 0);
            if (_disposed)
            {
                return;
            }

            var agents = _monitor.Resolve(MergedProbes());
            var encounters = _companionsShown() ? ShinyEncounters.Record(agents) : [];
            if (encounters.Count > 0)
            {
                _encountered(encounters);
            }

            _observed(agents);

            var json = JsonSerializer.Serialize(agents, HostBridge.JsonOptions);
            if (json == _lastPosted)
            {
                return;
            }

            _lastPosted = json;
            _publish(agents);
        }
        catch (Exception exception) when (exception is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
        }
        finally
        {
            Monitor.Exit(_refreshLock);
        }
    }

    public void Dispose()
    {
        _watcher.Dispose();
        _timer?.Dispose();
        lock (_refreshLock)
        {
            _disposed = true;
        }
    }

    private IEnumerable<PaneProbeModel> MergedProbes()
    {
        var extra = _extraProbes().ToDictionary(probe => probe.PaneId, StringComparer.Ordinal);
        foreach (var probe in _terminals.Probes())
        {
            if (extra.Remove(probe.PaneId, out var chat))
            {
                yield return chat with { Processes = [.. probe.Processes, .. chat.Processes], ProcessIds = [.. probe.ProcessIds ?? [], .. chat.ProcessIds ?? []] };
            }
            else
            {
                yield return probe;
            }
        }

        foreach (var chat in extra.Values)
        {
            yield return chat;
        }
    }
}
