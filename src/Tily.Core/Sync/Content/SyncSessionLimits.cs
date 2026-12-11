using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

public static class SyncSessionLimits
{
    public const int MaxPanesPerTab = 16;
    public const int MaxPanes = 64;
    public const int MaxBrowserPanes = 8;
    public const int MaxWorkspaces = 64;
    public const int MaxTabs = 256;
    public const int MaxDepth = SessionLimits.MaxDepth;
    public const int MaxNodes = SessionLimits.MaxNodes;
    public const int MaxPaneTextBytes = 1024 * 1024;
    public const int MaxTextBytes = 16 * 1024 * 1024;
    public const int MaxNoteChars = SessionLimits.MaxNoteChars;
}
