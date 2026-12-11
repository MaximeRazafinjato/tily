using System.Buffers;
using System.Globalization;
using System.Text;

namespace Tily.Core.Browser;

public static class DownloadPolicy
{
    private const string BlobScheme = "blob";
    private static readonly char[] TrailingIgnored = ['.', ' '];

    private static readonly HashSet<string> BlockedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle", ".bat", ".cmd", ".com", ".scr", ".pif",
        ".ps1", ".psm1", ".psd1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".lnk", ".url", ".reg",
        ".cpl", ".msc", ".jar", ".dll", ".sys", ".iso", ".img", ".vhd", ".vhdx", ".application", ".appref-ms",
        ".settingcontent-ms", ".library-ms", ".scf", ".chm", ".inf", ".gadget", ".xll", ".xla", ".xlam",
        ".msp", ".mst", ".diagcab", ".appinstaller", ".searchconnector-ms", ".ps1xml", ".psc1", ".ws", ".wsc",
        ".sct", ".vb", ".shb", ".shs", ".website", ".ocx",
    };

    public static bool IsBlocked(string? fileName)
    {
        var name = Path.GetFileName(fileName ?? string.Empty).TrimEnd(TrailingIgnored);
        return BlockedExtensions.Contains(Path.GetExtension(name));
    }

    public static string DisplayName(string? name)
    {
        var text = name ?? string.Empty;
        var shown = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            if (Rune.DecodeFromUtf16(text.AsSpan(index), out var rune, out var consumed) != OperationStatus.Done)
            {
                shown.Append($"⟨U+{(int)text[index]:X4}⟩");
                index++;
                continue;
            }

            if (IsInvisible(Rune.GetUnicodeCategory(rune)))
            {
                shown.Append($"⟨U+{rune.Value:X4}⟩");
            }
            else
            {
                shown.Append(text, index, consumed);
            }

            index += consumed;
        }

        return shown.ToString();
    }

    public static string? HostOf(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (uri.Scheme == BlobScheme)
        {
            return HostOf(uri.AbsolutePath);
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        return uri.IsDefaultPort ? uri.IdnHost : $"{uri.IdnHost}:{uri.Port}";
    }

    private static bool IsInvisible(UnicodeCategory category) =>
        category is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
