using System.Globalization;
using Tily.Core.Shortcuts;

namespace Tily.Core.Sync.Content;

public static class SyncShortcutsCodec
{
    public const string InvalidMessage = "Raccourcis reçus invalides : refusés.";
    public const string RefusedPrefix = "Raccourcis reçus refusés. ";

    private static readonly UnicodeCategory[] HiddenCategories =
    [
        UnicodeCategory.Control,
        UnicodeCategory.Format,
        UnicodeCategory.Surrogate,
        UnicodeCategory.PrivateUse,
        UnicodeCategory.OtherNotAssigned,
        UnicodeCategory.LineSeparator,
        UnicodeCategory.ParagraphSeparator,
        UnicodeCategory.SpaceSeparator,
        UnicodeCategory.NonSpacingMark,
        UnicodeCategory.EnclosingMark,
        UnicodeCategory.SpacingCombiningMark
    ];

    private static readonly char[] InvisibleFillers = ['\u115F', '\u1160', '\u3164', '\uFFA0', '\u2800'];

    public static SyncShortcutsPayloadModel Export(ShortcutSettingsModel shortcuts)
    {
        var overrides = ShortcutRules.Overrides(ShortcutRules.Resolve(shortcuts));
        return new SyncShortcutsPayloadModel
        {
            Format = SyncJson.CurrentFormat,
            Leader = overrides.Leader,
            LeaderTimeoutSeconds = overrides.LeaderTimeoutSeconds,
            Bindings = (overrides.Bindings ?? []).ToDictionary(
                pair => pair.Key,
                pair => new SyncShortcutBindingModel { Direct = pair.Value.Direct, Leader = pair.Value.Leader })
        };
    }

    public static ShortcutSettingsModel Validate(SyncShortcutsPayloadModel received)
    {
        var bindings = received.Bindings ?? new Dictionary<string, SyncShortcutBindingModel>();
        if (received.Format != SyncJson.CurrentFormat
            || !IsCanonical(received.Leader, ShortcutChord.Normalize, false)
            || bindings.Any(pair => !ShortcutCatalog.Contains(pair.Key) || !IsCanonical(pair.Value.Direct, ShortcutChord.Normalize, true) || !IsCanonical(pair.Value.Leader, ShortcutChord.NormalizeLeaderKey, true)))
        {
            throw new SyncException(InvalidMessage);
        }

        var resolution = ShortcutRules.Check(new ShortcutSettingsModel
        {
            Leader = received.Leader,
            LeaderTimeoutSeconds = received.LeaderTimeoutSeconds,
            Bindings = bindings.ToDictionary(pair => pair.Key, pair => new ShortcutBindingModel(pair.Value.Direct, pair.Value.Leader))
        });
        return resolution.Error is { } error ? throw new SyncException(RefusedPrefix + error) : resolution.Settings;
    }

    public static SyncShortcutsResultModel Apply(SyncShortcutsPayloadModel received, string dataDirectory)
    {
        var resolved = Validate(received);
        var repository = new ShortcutSettingsRepository(dataDirectory);
        var applied = Export(resolved);
        var changed = !SyncJson.Write(applied).AsSpan().SequenceEqual(SyncJson.Write(Export(repository.Load())));
        if (changed)
        {
            repository.Save(resolved);
        }

        return new SyncShortcutsResultModel(applied, changed);
    }

    private static bool IsCanonical(string? chord, Func<string?, string?> normalize, bool allowEmpty) => chord switch
    {
        null => true,
        "" => allowEmpty,
        _ => normalize(chord) == chord && chord.All(IsVisible)
    };

    private static bool IsVisible(char character) =>
        !HiddenCategories.Contains(char.GetUnicodeCategory(character)) && !InvisibleFillers.Contains(character);
}
