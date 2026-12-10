using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tily.Core.Browser;

public sealed record BrowserPageKeyModel(string Key, string Code, bool CtrlKey, bool ShiftKey, bool AltKey);

internal sealed record BrowserPageKeyMessageModel(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("secret")] string? Secret,
    [property: JsonPropertyName("key")] string? Key,
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("ctrlKey")] bool CtrlKey,
    [property: JsonPropertyName("shiftKey")] bool ShiftKey,
    [property: JsonPropertyName("altKey")] bool AltKey);

public static class BrowserPageScript
{
    public const string KeyMessage = "tily.key";
    private const string ChordsToken = "__CHORDS__";
    private const string SecretToken = "__SECRET__";

    private const string Template = """
        (() => {
          if (window.top !== window || !window.chrome || !window.chrome.webview) {
            return;
          }
          window.__tilyChords = new Set(__CHORDS__);
          if (window.__tilyKeys) {
            return;
          }
          window.__tilyKeys = true;
          const secret = __SECRET__;
          const post = window.chrome.webview.postMessage.bind(window.chrome.webview);
          const stringify = JSON.stringify;
          const modifiers = ['Control', 'Shift', 'Alt', 'AltGraph', 'Meta'];
          const keyOf = (event) => {
            const key = event.key;
            if (modifiers.includes(key)) {
              return null;
            }
            if (key === ' ' || event.code === 'Space') {
              return 'Space';
            }
            if (key === '+') {
              return 'Plus';
            }
            if (key.length === 1 && key >= '!' && key <= '~') {
              return key.toUpperCase();
            }
            const letter = /^Key([A-Z])$/.exec(event.code);
            if (letter) {
              return letter[1];
            }
            const digit = /^Digit([0-9])$/.exec(event.code);
            if (digit) {
              return digit[1];
            }
            return key.length === 1 ? key.toUpperCase() : key;
          };
          const chordOf = (event) => {
            const key = keyOf(event);
            if (!key) {
              return null;
            }
            const character = (key.length === 1 && !/^[A-Z]$/.test(key)) || key === 'Plus';
            return [event.ctrlKey && 'Ctrl', event.altKey && 'Alt', event.shiftKey && !character && 'Shift', key].filter(Boolean).join('+');
          };
          window.addEventListener('keydown', (event) => {
            if (!event.isTrusted || event.isComposing || window.__tilyDriving || !window.__tilyChords.has(chordOf(event))) {
              return;
            }
            event.preventDefault();
            event.stopImmediatePropagation();
            post('{"type":"tily.key","secret":' + stringify(secret) + ',"key":' + stringify(String(event.key)) + ',"code":' + stringify(String(event.code)) + ',"ctrlKey":' + (event.ctrlKey === true) + ',"shiftKey":' + (event.shiftKey === true) + ',"altKey":' + (event.altKey === true) + '}');
          }, true);
        })();
        """;

    private const string ChordsTemplate = """
        (() => {
          if (window.top === window && window.__tilyKeys) {
            window.__tilyChords = new Set(__CHORDS__);
          }
        })();
        """;

    public static string Keys(IEnumerable<string> chords, string secret) =>
        Template
            .Replace(ChordsToken, SerializedChords(chords), StringComparison.Ordinal)
            .Replace(SecretToken, JsonSerializer.Serialize(secret), StringComparison.Ordinal);

    public static string Chords(IEnumerable<string> chords) => ChordsTemplate.Replace(ChordsToken, SerializedChords(chords), StringComparison.Ordinal);

    public static BrowserPageKeyModel? ReadKey(string? message, string secret)
    {
        if (message is null)
        {
            return null;
        }

        try
        {
            var key = JsonSerializer.Deserialize<BrowserPageKeyMessageModel>(message);
            return key is { Type: KeyMessage, Secret: { } received, Key: { } name, Code: { } code } && SameSecret(received, secret)
                ? new BrowserPageKeyModel(name, code, key.CtrlKey, key.ShiftKey, key.AltKey)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool SameSecret(string received, string secret) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(received), Encoding.UTF8.GetBytes(secret));

    private static string SerializedChords(IEnumerable<string> chords) => JsonSerializer.Serialize(chords.Distinct().ToArray());
}
