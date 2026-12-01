namespace Tily.Core.Mcp;

public static class McpReview
{
    public const string Remarks = "reviewRemarks";
    public const string Reply = "reviewReply";
    public const string Suggest = "reviewSuggest";

    public static bool Handles(string tool) => tool is Remarks or Reply or Suggest;
}
