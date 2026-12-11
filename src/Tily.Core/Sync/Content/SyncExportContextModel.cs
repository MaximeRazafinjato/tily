namespace Tily.Core.Sync.Content;

public sealed record SyncExportContextModel(
    SyncPathContextModel Paths,
    bool Addresses,
    IReadOnlyDictionary<string, string> Text,
    long SessionVersion);
