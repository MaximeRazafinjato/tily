using Windows.ApplicationModel.DataTransfer;

namespace Tily.Host.Bridge;

public static class SecretClipboard
{
    public static void Copy(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContentWithOptions(package, new ClipboardContentOptions { IsAllowedInHistory = false, IsRoamable = false });
    }
}
