namespace Tily.Core.Sync.Google;

internal sealed record GoogleLoopbackRequestModel(string Method, string Path, string? Host, IReadOnlyDictionary<string, string>? Query);
