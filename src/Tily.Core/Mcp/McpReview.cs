namespace Tily.Core.Mcp;

public static class McpReview
{
    public const string Remarks = "reviewRemarks";
    public const string Reply = "reviewReply";

    public static bool Handles(string tool) => tool is Remarks or Reply;
}
