namespace Tily.Core.Sync.Content;

internal static class SyncDependentPayloads
{
    public static byte[]? Reattached(SyncCategory category, byte[] payload, long fromSessionVersion, long toSessionVersion)
    {
        try
        {
            return category switch
            {
                SyncCategory.Addresses => Reattached<SyncAddressesPayloadModel>(payload, fromSessionVersion, addresses => addresses.SessionVersion, addresses => addresses with { SessionVersion = toSessionVersion }),
                SyncCategory.Notes => Reattached<SyncNotesPayloadModel>(payload, fromSessionVersion, notes => notes.SessionVersion, notes => notes with { SessionVersion = toSessionVersion }),
                SyncCategory.Text => Reattached<SyncTextPayloadModel>(payload, fromSessionVersion, text => text.SessionVersion, text => text with { SessionVersion = toSessionVersion }),
                _ => null
            };
        }
        catch (SyncException)
        {
            return null;
        }
    }

    private static byte[]? Reattached<T>(byte[] payload, long fromSessionVersion, Func<T, long> sessionVersionOf, Func<T, T> reattach)
    {
        var read = SyncJson.Read<T>(payload);
        return sessionVersionOf(read) == fromSessionVersion ? SyncJson.Write(reattach(read)) : null;
    }
}
