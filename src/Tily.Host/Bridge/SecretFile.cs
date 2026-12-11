using System.Runtime.InteropServices;
using Tily.Core.Sync;
using Tily.Core.Sync.Local;

namespace Tily.Host.Bridge;

public static class SecretFile
{
    public static async Task<(bool Saved, string Message)?> SaveRecoveryKeyAsync(nint windowHandle, string recoveryKey, string deviceName)
    {
        string? path;
        try
        {
            path = await PathPicker.SaveTextAsync(windowHandle, SyncRecoveryKeyFile.SuggestedName);
        }
        catch (COMException)
        {
            return (false, SyncRecoveryKeyFile.WriteFailed);
        }

        if (path is null)
        {
            return null;
        }

        var content = SyncRecoveryKeyFile.Content(recoveryKey, deviceName, DateTimeOffset.Now);
        try
        {
            await Task.Run(() => SyncRecoveryKeyFile.Write(path, content));
            return (true, SyncRecoveryKeyFile.Saved(path));
        }
        catch (SyncException exception)
        {
            return (false, exception.Message);
        }
    }
}
