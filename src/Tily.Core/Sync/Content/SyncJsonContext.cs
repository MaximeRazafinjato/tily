using System.Text.Json.Serialization;
using Tily.Core.Appearance;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync.Content;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.Never)]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(SyncPreferencesPayloadModel))]
[JsonSerializable(typeof(SyncShortcutsPayloadModel))]
[JsonSerializable(typeof(SyncSessionPayloadModel))]
[JsonSerializable(typeof(SyncAddressesPayloadModel))]
[JsonSerializable(typeof(SyncNotesPayloadModel))]
[JsonSerializable(typeof(SyncTextPayloadModel))]
[JsonSerializable(typeof(SyncRegistryFileModel))]
[JsonSerializable(typeof(SyncRegistryEntryModel))]
[JsonSerializable(typeof(IReadOnlyList<SyncDeviceNameModel>))]
[JsonSerializable(typeof(SyncKeyringFileModel))]
[JsonSerializable(typeof(SyncKeyringModel))]
[JsonSerializable(typeof(IReadOnlyList<SyncPreviousKeyModel>))]
[JsonSerializable(typeof(SyncEnvelopeModel))]
[JsonSerializable(typeof(SyncPairingDepositModel))]
[JsonSerializable(typeof(SyncPairingReplyModel))]
[JsonSerializable(typeof(SyncRegistryKind))]
[JsonSerializable(typeof(SyncEndorsementKind))]
[JsonSerializable(typeof(SyncJoinMethod))]
[JsonSerializable(typeof(AmbianceGradientType))]
[JsonSerializable(typeof(AmbianceFit))]
[JsonSerializable(typeof(AmbianceAlertEffect))]
[JsonSerializable(typeof(SnowIntensity))]
internal sealed partial class SyncJsonContext : JsonSerializerContext;
