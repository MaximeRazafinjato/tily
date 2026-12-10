namespace Tily.Core.Sync.Crypto;

public sealed record SyncPairingKeysModel(byte[] MacKey, byte[] NameKey, string DepositName, string ReplyName);
