using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine
{
    public static readonly TimeSpan PairingLifetime = TimeSpan.FromMinutes(10);

    private const int PairingNonceBytes = 16;
    private const int MacBytes = 32;
    private const int MaxDeviceNameBytes = 1024;
    private static readonly byte[] DeviceNameAad = Encoding.UTF8.GetBytes("tily-sync/appairage/nom/v1");
    private static readonly byte[] DeviceIdPrefix = Encoding.UTF8.GetBytes("tily-sync/appareil/v1\0");

    private SyncPairingSessionModel? _pairing;
    private SyncPairingJoinModel? _joining;
    private bool _pairingConsumed;
    private readonly List<(string FileId, DateTimeOffset ExpiresAt)> _replies = [];

    public SyncPairingSessionModel StartPairing()
    {
        var code = SyncPairingCode.New();
        _pairing = new SyncPairingSessionModel(code, time.GetUtcNow() + PairingLifetime) { Keys = SyncPairingCode.Derive(code) };
        _pairingConsumed = false;
        return _pairing;
    }

    public async Task<SyncPairingRequestModel?> PollDepositAsync(SyncPairingSessionModel session, CancellationToken token)
    {
        await DeleteExpiredRepliesAsync(token);
        RequireCurrent(session);
        if (time.GetUtcNow() > session.ExpiresAt)
        {
            await ForgetCodeAsync(session, token);
            throw new SyncException(SyncMessages.ExpiredPairingCode);
        }

        var deposits = (await store.ListAsync(token)).Where(file => file.Name == session.Keys.DepositName).ToList();
        if (_pairingConsumed || deposits.Count == 0)
        {
            return null;
        }

        try
        {
            var deposit = await ReadDepositAsync(deposits, token);
            var request = Authenticate(deposit, session.Keys);
            var state = await FreshMemberStateAsync(token);
            RequireUniqueName(NamesOf(state), request.Name, null);
            if (SyncRegistryRules.Contains(state.Head.Devices, request.Id))
            {
                throw new SyncException(SyncMessages.InvalidPairingCode);
            }

            _pairingConsumed = true;
            return request;
        }
        catch (SyncException)
        {
            await ForgetCodeAsync(session, token);
            throw;
        }
    }

    public async Task ConfirmPairingAsync(
        SyncPairingSessionModel session,
        SyncPairingRequestModel request,
        bool confirmed,
        IReadOnlyDictionary<SyncCategory, long> heads,
        CancellationToken token)
    {
        RequireCurrent(session);
        await ForgetCodeAsync(session, token);
        if (!confirmed)
        {
            return;
        }

        if (time.GetUtcNow() > session.ExpiresAt)
        {
            throw new SyncException(SyncMessages.ExpiredPairingCode);
        }

        var commit = await CommitAsync(FreshMemberStateAsync, state => PairChange(state!, request), token);
        var head = commit.State.Head;
        var reply = new SyncPairingReplyModel
        {
            Format = SyncJson.CurrentFormat,
            RegistrySequence = head.Sequence,
            RegistryHead = commit.State.HeadHash,
            Heads = SyncCategories.All.Where(heads.ContainsKey).ToDictionary(SyncCategories.Id, category => heads[category]),
            Mac = SyncBase64.Encode(ReplyMac(session.Keys.MacKey, request.Nonce, head.Sequence, commit.State.HeadHash, heads))
        };
        var created = await CreateJsonAsync(session.Keys.ReplyName, reply, token);
        _replies.Add((created.Id, time.GetUtcNow() + PairingLifetime));
    }

    public async Task<SyncPairingJoinModel> DepositAsync(string code, string deviceName, CancellationToken token)
    {
        RequireDeviceName(deviceName);
        var pairingKeys = SyncPairingCode.Derive(code);
        var signing = SyncKeys.NewSigning();
        var exchange = SyncKeys.NewExchange();
        var nonce = RandomNumberGenerator.GetBytes(PairingNonceBytes);
        var name = SyncSealed.Seal(pairingKeys.NameKey, Encoding.UTF8.GetBytes(deviceName), DeviceNameAad);
        var signingKey = SyncBase64.Encode(signing.PublicKey);
        var exchangeKey = SyncBase64.Encode(exchange.PublicKey);
        var nonceText = SyncBase64.Encode(nonce);
        var signature = SyncBase64.Encode(SyncSignature.Sign(signing.PrivateKey, SyncSigned.Depot, DepositSigned(name, signingKey, exchangeKey, nonceText)));
        var deposit = new SyncPairingDepositModel
        {
            Format = SyncJson.CurrentFormat,
            Name = name,
            SigningKey = signingKey,
            ExchangeKey = exchangeKey,
            Nonce = nonceText,
            Signature = signature,
            Mac = SyncBase64.Encode(DepositMac(pairingKeys.MacKey, name, signingKey, exchangeKey, nonceText, signature))
        };
        await CreateJsonAsync(pairingKeys.DepositName, deposit, token);
        _joining = new SyncPairingJoinModel(DeviceIdOf(signing.PublicKey, exchange.PublicKey), deviceName, SyncFingerprint.Of(signing.PublicKey, exchange.PublicKey), time.GetUtcNow() + PairingLifetime)
        {
            Signing = signing,
            Exchange = exchange,
            Nonce = nonce,
            Keys = pairingKeys
        };
        return _joining;
    }

    public async Task<SyncPairingResultModel?> PollReplyAsync(SyncPairingJoinModel join, CancellationToken token)
    {
        if (_joining is null || !ReferenceEquals(_joining.Keys, join.Keys))
        {
            throw new SyncException(SyncEngineMessages.NoPairing);
        }

        if (time.GetUtcNow() > join.ExpiresAt)
        {
            await CancelPairingAsync(token);
            throw new SyncException(SyncMessages.ExpiredPairingCode);
        }

        var replies = await ReadNamedAsync<SyncPairingReplyModel>(await store.ListAsync(token), join.Keys.ReplyName, MaxPairingBytes, token);
        foreach (var (_, reply) in replies)
        {
            if (AuthenticHeads(reply, join) is not { } heads)
            {
                continue;
            }

            var device = new SyncDeviceKeysModel(join.DeviceId, join.Signing.PrivateKey, join.Exchange.PrivateKey, []);
            var state = await AnchoredStateAsync(reply.RegistrySequence, reply.RegistryHead, device, true, token);
            registry.Save(new SyncLocalRegistryModel(state.File.Entries, state.File.Endorsements, state.HeadHash));
            keys.Save(state.Device);
            _state = state;
            await CancelPairingAsync(token);
            return new SyncPairingResultModel(heads, SyncRegistryChain.HashOf(state.File.Entries[0]));
        }

        return null;
    }

    public async Task CancelPairingAsync(CancellationToken token)
    {
        if (_pairing is { } pairing)
        {
            await ForgetCodeAsync(pairing, token);
        }

        if (_joining is { } joining)
        {
            _joining = null;
            await DeleteAllNamedAsync(joining.Keys.DepositName, token);
            await DeleteAllNamedAsync(joining.Keys.ReplyName, token);
        }

        foreach (var (fileId, _) in _replies.ToList())
        {
            await store.DeleteAsync(fileId, token);
        }

        _replies.Clear();
    }

    private SyncRegistryChangeModel PairChange(SyncEngineStateModel state, SyncPairingRequestModel request)
    {
        var names = NamesOf(state);
        RequireUniqueName(names, request.Name, null);
        if (SyncRegistryRules.Contains(state.Head.Devices, request.Id))
        {
            throw new SyncException(SyncMessages.InvalidPairingCode);
        }

        var added = new SyncRegistryDeviceModel { Id = request.Id, SigningKey = request.SigningKey, ExchangeKey = request.ExchangeKey };
        var entry = NextEntry(
            state,
            SyncRegistryKind.Pair,
            state.Device.DeviceId,
            state.DataKey,
            [.. state.Head.Devices, added],
            [.. names, NameOf(request.Id, request.Name, time.GetUtcNow(), SyncJoinMethod.Code)],
            state.Head.Recovery,
            state.Head.Passphrase);
        return new SyncRegistryChangeModel(entry, state.Device.SigningPrivate, null, state.DataKey, file => file, state.Device);
    }

    private async Task<SyncPairingDepositModel> ReadDepositAsync(IReadOnlyList<SyncRemoteFileModel> deposits, CancellationToken token)
    {
        foreach (var file in deposits)
        {
            if (await store.ReadAsync(file, MaxPairingBytes, token) is { } bytes)
            {
                return SyncJson.Read<SyncPairingDepositModel>(bytes);
            }
        }

        throw new SyncException(SyncMessages.InvalidPairingCode);
    }

    private static SyncPairingRequestModel Authenticate(SyncPairingDepositModel deposit, SyncPairingKeysModel pairingKeys)
    {
        var mac = SyncBase64.Decode(deposit.Mac, MacBytes);
        if (!CryptographicOperations.FixedTimeEquals(mac, DepositMac(pairingKeys.MacKey, deposit.Name, deposit.SigningKey, deposit.ExchangeKey, deposit.Nonce, deposit.Signature)))
        {
            throw new SyncException(SyncMessages.InvalidPairingCode);
        }

        var signingPublic = SyncPublicKeys.Import(deposit.SigningKey, SyncKeyUse.Signing);
        var exchangePublic = SyncPublicKeys.Import(deposit.ExchangeKey, SyncKeyUse.Exchange);
        var nonce = SyncBase64.DecodeExact(deposit.Nonce, PairingNonceBytes);
        var signature = SyncBase64.Decode(deposit.Signature, SyncSignature.Length);
        if (!SyncSignature.Verify(signingPublic, SyncSigned.Depot, DepositSigned(deposit.Name, deposit.SigningKey, deposit.ExchangeKey, deposit.Nonce), signature))
        {
            throw new SyncException(SyncMessages.InvalidPairingCode);
        }

        var name = DecodeName(SyncSealed.Open(pairingKeys.NameKey, deposit.Name, DeviceNameAad, MaxDeviceNameBytes));
        return new SyncPairingRequestModel(DeviceIdOf(signingPublic, exchangePublic), name, SyncFingerprint.Of(signingPublic, exchangePublic))
        {
            SigningKey = deposit.SigningKey,
            ExchangeKey = deposit.ExchangeKey,
            Nonce = nonce
        };
    }

    private static string DecodeName(byte[] bytes)
    {
        try
        {
            var name = new UTF8Encoding(false, true).GetString(bytes);
            return SyncDeviceNames.IsValid(name) ? name : throw new SyncException(SyncEngineMessages.InvalidDeviceName);
        }
        catch (ArgumentException)
        {
            throw new SyncException(SyncEngineMessages.InvalidDeviceName);
        }
    }

    private void RequireCurrent(SyncPairingSessionModel session)
    {
        if (_pairing is null || !ReferenceEquals(_pairing.Keys, session.Keys))
        {
            throw new SyncException(SyncEngineMessages.NoPairing);
        }
    }

    private async Task ForgetCodeAsync(SyncPairingSessionModel session, CancellationToken token)
    {
        if (_pairing is not null && ReferenceEquals(_pairing.Keys, session.Keys))
        {
            _pairing = null;
            _pairingConsumed = false;
        }

        await DeleteAllNamedAsync(session.Keys.DepositName, token);
    }

    private async Task DeleteExpiredRepliesAsync(CancellationToken token)
    {
        var now = time.GetUtcNow();
        foreach (var reply in _replies.Where(reply => reply.ExpiresAt < now).ToList())
        {
            await store.DeleteAsync(reply.FileId, token);
            _replies.Remove(reply);
        }
    }

    private static IReadOnlyDictionary<SyncCategory, long>? AuthenticHeads(SyncPairingReplyModel reply, SyncPairingJoinModel join)
    {
        try
        {
            var heads = HeadsOf(reply);
            var mac = SyncBase64.Decode(reply.Mac, MacBytes);
            return heads is not null && CryptographicOperations.FixedTimeEquals(mac, ReplyMac(join.Keys.MacKey, join.Nonce, reply.RegistrySequence, reply.RegistryHead, heads))
                ? heads
                : null;
        }
        catch (SyncException)
        {
            return null;
        }
    }

    private static IReadOnlyDictionary<SyncCategory, long>? HeadsOf(SyncPairingReplyModel reply)
    {
        var heads = new Dictionary<SyncCategory, long>();
        foreach (var (id, version) in reply.Heads)
        {
            if (!SyncCategories.TryParse(id, out var category) || version is < 0 or > SyncBlobCodec.MaxVersion)
            {
                return null;
            }

            heads[category] = version;
        }

        return heads;
    }

    private static string DeviceIdOf(byte[] signingPublic, byte[] exchangePublic) =>
        SyncHex.IdOf(SHA256.HashData([.. DeviceIdPrefix, .. SyncCanonical.Encode(signingPublic, exchangePublic)]));

    private static byte[] DepositSigned(string name, string signingKey, string exchangeKey, string nonce) =>
        SyncCanonical.Encode(Utf8(name), Utf8(signingKey), Utf8(exchangeKey), Utf8(nonce));

    private static byte[] DepositMac(byte[] macKey, string name, string signingKey, string exchangeKey, string nonce, string signature) =>
        HMACSHA256.HashData(macKey, SyncCanonical.Encode(Utf8(name), Utf8(signingKey), Utf8(exchangeKey), Utf8(nonce), Utf8(signature)));

    private static byte[] ReplyMac(byte[] macKey, byte[] nonce, int sequence, string headHash, IReadOnlyDictionary<SyncCategory, long> heads)
    {
        var fields = new List<byte[]> { nonce, Utf8(sequence.ToString(CultureInfo.InvariantCulture)), Utf8(headHash) };
        foreach (var category in SyncCategories.All.Where(heads.ContainsKey))
        {
            fields.Add(Utf8(SyncCategories.Id(category)));
            fields.Add(Utf8(heads[category].ToString(CultureInfo.InvariantCulture)));
        }

        return HMACSHA256.HashData(macKey, SyncCanonical.Encode([.. fields]));
    }

    private static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value);
}
