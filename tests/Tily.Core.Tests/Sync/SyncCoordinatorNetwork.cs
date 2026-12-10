using System.Security.Cryptography;
using System.Text.Json;
using Tily.Core.Session;
using Tily.Core.Settings;
using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Tily.Core.Tests.Sync.Content;
using Tily.Core.Tests.Sync.Engine;

namespace Tily.Core.Tests.Sync;

internal sealed class SyncCoordinatorNetwork : IDisposable
{
    public SyncEngineNetwork Engines { get; } = new();

    public CancellationToken Token => Engines.Token;

    public async Task<(SyncCoordinatorTestPc Desktop, SyncCoordinatorTestPc Laptop)> PairAsync(SyncCategoriesModel? categories = null)
    {
        var (desktop, _) = await Engines.ActivatedAsync("BUREAU");
        var laptop = await Engines.PairedAsync(desktop, "PORTABLE");
        return (Wrap(desktop, categories), Wrap(laptop, categories));
    }

    public SyncCoordinatorTestPc Wrap(SyncEngineTestPc pc, SyncCategoriesModel? categories = null)
    {
        var wrapped = new SyncCoordinatorTestPc(pc, Engines.Time);
        wrapped.SetCategories(categories ?? SyncCategoriesModel.Default);
        return wrapped;
    }

    public void Dispose() => Engines.Dispose();
}

internal sealed class SyncCoordinatorTestPc
{
    public SyncCoordinatorTestPc(SyncEngineTestPc pc, TimeProvider time)
    {
        Pc = pc;
        new SettingsService(pc.Directory).Load();
        Settings = new SyncSettingsRepository(pc.Directory);
        Backups = new SyncBackupStore(pc.Directory, time);
        Coordinator = new SyncCoordinator(pc.Directory, pc.Engine, Settings, Backups, time) { PathContext = (_, _) => SyncSessionFixture.Paths };
        WriteSession(SyncSessionFixture.Local());
    }

    public SyncEngineTestPc Pc { get; }
    public SyncSettingsRepository Settings { get; }
    public SyncBackupStore Backups { get; }
    public SyncCoordinator Coordinator { get; }
    public SettingsModel Local { get; } = new();
    public string Directory => Pc.Directory;

    public void SetCategories(SyncCategoriesModel categories) => Settings.Save(Settings.Load() with { Categories = categories });

    public void WriteSession(SessionModel session) =>
        AtomicFile.Write(Path.Combine(Directory, SyncBackupStore.SessionFileName), JsonSerializer.Serialize(session, SessionRepository.JsonOptions));

    public SessionModel ReadSession() =>
        JsonSerializer.Deserialize<SessionModel>(File.ReadAllText(Path.Combine(Directory, SyncBackupStore.SessionFileName)), SessionRepository.JsonOptions)!;

    public void WriteText(string paneId, string text)
    {
        var directory = System.IO.Directory.CreateDirectory(Path.Combine(Directory, PaneTextRepository.DirectoryName));
        AtomicFile.Write(Path.Combine(directory.FullName, paneId + ".txt"), text);
    }

    public Task<SyncSendResultModel> SendAsync(bool force = false, bool automatic = false) =>
        Coordinator.SendAsync(new SyncSendRequestModel(Local, force, automatic), CancellationToken.None);

    public Task<SyncFetchResultModel> FetchAsync() =>
        Coordinator.FetchAsync(new SyncFetchRequestModel(Local), CancellationToken.None);

    public SyncApplicationModel Saved(SyncApplicationModel application)
    {
        if (application.Session is { } session)
        {
            WriteSession(session);
            foreach (var (paneId, text) in application.Text)
            {
                WriteText(paneId, text);
            }

            Coordinator.SessionApplied(session, Local);
        }

        return application;
    }

    public async Task<SyncApplicationModel> ReceiveAsync(bool validate = false)
    {
        var fetched = await FetchAsync();
        return Saved(Coordinator.Apply(fetched.Pending!, validate, 1));
    }

    public IReadOnlyDictionary<string, string> Hashes(Func<string, bool>? include = null) =>
        System.IO.Directory.EnumerateFiles(Directory, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Directory, path))
            .Where(path => include?.Invoke(path) ?? true)
            .ToDictionary(path => path, path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(Directory, path)))));
}
