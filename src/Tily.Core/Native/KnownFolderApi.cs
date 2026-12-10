using System.Runtime.InteropServices;

namespace Tily.Core.Native;

public static class KnownFolderApi
{
    public static readonly Guid Downloads = new("374DE290-123F-4565-9164-39C4925E467B");

    [DllImport("shell32.dll", EntryPoint = "SHGetKnownFolderPath")]
    public static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid folderId, uint flags, nint token, out nint path);
}
