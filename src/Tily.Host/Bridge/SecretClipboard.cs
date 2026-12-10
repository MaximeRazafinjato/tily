using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;

namespace Tily.Host.Bridge;

public static class SecretClipboard
{
    public const string CopyFailed = "La clé de secours n'a pas pu être copiée : recopiez-la à la main.";

    public static bool TryCopy(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        try
        {
            if (!Clipboard.SetContentWithOptions(package, new ClipboardContentOptions { IsAllowedInHistory = false, IsRoamable = false }))
            {
                return false;
            }

            Clipboard.Flush();
            return true;
        }
        catch (Exception exception) when (exception is COMException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
