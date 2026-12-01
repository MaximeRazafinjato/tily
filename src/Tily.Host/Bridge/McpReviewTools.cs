using System.Text.Json;
using Tily.Core.Git;
using Tily.Core.Mcp;
using Tily.Core.Review;
using Tily.Core.Session;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class McpReviewTools
{
    private const string NoFolder = "Indiquez le dossier du dépôt.";

    private readonly ReviewAgentRemarks _remarks;
    private readonly Action<object> _broadcast;

    public McpReviewTools(string dataDirectory, Action<object> broadcast)
    {
        _remarks = new ReviewAgentRemarks(new GitRunner(), new ReviewStateRepository(dataDirectory));
        _broadcast = broadcast;
    }

    public McpPipeResponseModel? Handle(McpPipeRequestModel request)
    {
        if (!McpReview.Handles(request.Tool))
        {
            return null;
        }

        try
        {
            var folder = Text(request.Arguments, "path") ?? throw new ReviewException(NoFolder);
            object result = request.Tool switch
            {
                McpReview.Remarks => _remarks.List(folder),
                McpReview.Suggest => Suggest(request.Arguments, folder),
                _ => Reply(request.Arguments, folder)
            };
            return McpPipeResponseModel.Success(JsonSerializer.SerializeToElement(result, SessionRepository.JsonOptions));
        }
        catch (Exception exception) when (exception is ReviewException or GitCommandException or IOException or UnauthorizedAccessException)
        {
            return McpPipeResponseModel.Failure(UserErrorMessage.Of(exception));
        }
    }

    private ReviewAgentRemarkModel Reply(JsonElement? arguments, string folder)
    {
        var remark = _remarks.Reply(folder, Text(arguments, "id"), Text(arguments, "reply"));
        _broadcast(new { type = "review.changed", root = _remarks.RootOf(folder) });
        return remark;
    }

    private ReviewAgentRemarkModel Suggest(JsonElement? arguments, string folder)
    {
        var remark = _remarks.Suggest(folder, Text(arguments, "file"), Number(arguments, "line"), Number(arguments, "endLine"), Text(arguments, "text"));
        _broadcast(new { type = "review.changed", root = _remarks.RootOf(folder) });
        return remark;
    }

    private static int Number(JsonElement? arguments, string name) =>
        arguments is { ValueKind: JsonValueKind.Object } values && values.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : 0;

    private static string? Text(JsonElement? arguments, string name) =>
        arguments is { ValueKind: JsonValueKind.Object } values && values.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
