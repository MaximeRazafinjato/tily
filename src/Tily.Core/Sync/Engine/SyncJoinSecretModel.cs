using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync.Engine;

public sealed record SyncJoinSecretModel(SyncJoinMethod Method, string Secret);
