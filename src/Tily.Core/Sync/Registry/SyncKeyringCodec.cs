using System.Text;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Registry;

public static class SyncKeyringCodec
{
    public const string RecoveryRecipient = "recovery";
    public const string PassphraseRecipient = "passphrase";
    public const int MaxPayloadBytes = 128 * 1024;

    private const string DevicePrefix = "device:";

    public static string DeviceRecipient(string deviceId) => DevicePrefix + deviceId;

    public static SyncKeyringFileModel Sign(SyncKeyringModel keyring, string signer, byte[] signingPrivate)
    {
        var payload = SyncJson.Write(keyring with { Signer = signer });
        return new SyncKeyringFileModel
        {
            Format = SyncJson.CurrentFormat,
            Payload = SyncBase64.Encode(payload),
            Signature = SyncBase64.Encode(SyncSignature.Sign(signingPrivate, SyncSigned.Trousseau, payload))
        };
    }

    public static SyncKeyringModel Verify(SyncKeyringFileModel file, SyncRegistryEntryModel head, string headHash, SyncRegistryDeviceModel? departedSigner = null)
    {
        if (file.Format != SyncJson.CurrentFormat)
        {
            throw new SyncException(file.Format > SyncJson.CurrentFormat ? SyncMessages.NewerFormat : SyncMessages.Invalid);
        }

        var payload = SyncBase64.Decode(file.Payload, MaxPayloadBytes);
        var signature = SyncBase64.Decode(file.Signature, SyncSignature.Length);
        var signer = SignersOf(head, departedSigner).FirstOrDefault(device =>
            SyncSignature.Verify(SyncPublicKeys.Import(device.SigningKey, SyncKeyUse.Signing), SyncSigned.Trousseau, payload, signature))
            ?? throw new SyncException(SyncMessages.UnknownDevice);
        var keyring = SyncJson.Read<SyncKeyringModel>(payload);
        var consistent = string.Equals(keyring.Signer, signer.Id, StringComparison.Ordinal)
            && keyring.RegistrySequence == head.Sequence
            && string.Equals(keyring.RegistryHead, headHash, StringComparison.Ordinal)
            && string.Equals(keyring.DataKeyId, head.DataKeyId, StringComparison.Ordinal)
            && HasExpectedRecipients(keyring, head);
        return consistent ? keyring : throw new SyncException(SyncMessages.RegistryInconsistent);
    }

    public static SyncEnvelopeModel? EnvelopeFor(SyncKeyringModel keyring, string recipient) =>
        keyring.Envelopes.FirstOrDefault(envelope => string.Equals(envelope.Recipient, recipient, StringComparison.Ordinal));

    public static string SealPrevious(byte[] dataKey, string dataKeyId, IReadOnlyList<SyncDataKeyModel> previous)
    {
        if (previous.Count > SyncDataKeysModel.MaxKeys)
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        IReadOnlyList<SyncPreviousKeyModel> sealedKeys = previous
            .Select(key => new SyncPreviousKeyModel { Id = key.Id, Key = SyncBase64.Encode(key.Key) })
            .ToList();
        return SyncSealed.Seal(dataKey, SyncJson.Write(sealedKeys), PreviousAssociatedData(dataKeyId));
    }

    public static IReadOnlyList<SyncDataKeyModel> OpenPrevious(SyncKeyringModel keyring, byte[] dataKey)
    {
        var plain = SyncSealed.Open(dataKey, keyring.Previous, PreviousAssociatedData(keyring.DataKeyId), MaxPayloadBytes);
        var sealedKeys = SyncJson.Read<IReadOnlyList<SyncPreviousKeyModel>>(plain);
        if (sealedKeys.Count > SyncDataKeysModel.MaxKeys || sealedKeys.Any(key => key is null))
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        var keys = sealedKeys
            .Select(key => new SyncDataKeyModel(key.Id, SyncBase64.DecodeExact(key.Key, SyncKeys.DataKeyBytes)))
            .ToList();
        return keys.All(key => string.Equals(SyncKeys.DataKeyIdOf(key.Key), key.Id, StringComparison.Ordinal))
            ? keys
            : throw new SyncException(SyncMessages.Undecryptable);
    }

    private static IEnumerable<SyncRegistryDeviceModel> SignersOf(SyncRegistryEntryModel head, SyncRegistryDeviceModel? departedSigner) =>
        departedSigner is not null
        && string.Equals(departedSigner.Id, head.Signer, StringComparison.Ordinal)
        && !SyncRegistryRules.Contains(head.Devices, head.Signer)
            ? head.Devices.Append(departedSigner)
            : head.Devices;

    private static bool HasExpectedRecipients(SyncKeyringModel keyring, SyncRegistryEntryModel head)
    {
        var expected = head.Devices.Select(device => DeviceRecipient(device.Id)).Append(RecoveryRecipient).ToHashSet(StringComparer.Ordinal);
        if (head.Passphrase is not null)
        {
            expected.Add(PassphraseRecipient);
        }

        var recipients = keyring.Envelopes.Select(envelope => envelope?.Recipient).ToList();
        return recipients.Count == expected.Count && recipients.All(recipient => recipient is not null && expected.Remove(recipient));
    }

    private static byte[] PreviousAssociatedData(string dataKeyId) => Encoding.UTF8.GetBytes($"tily-sync/trousseau/precedentes/{dataKeyId}");
}
