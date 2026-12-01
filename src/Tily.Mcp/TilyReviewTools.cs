using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Tily.Core.Mcp;

namespace Tily.Mcp;

internal static class TilyReviewTools
{
    private const string RemarksDescription =
        "Remarques de revue que l’utilisateur vous a envoyées depuis la revue de branche de Tily, pour la branche du dépôt de votre dossier courant : "
        + "identifiant, fichier, lignes (suivies si le code a bougé), texte, lignes citées, et votre réponse si vous en avez déjà donné une. "
        + "Une fois une remarque traitée, dites ce que vous avez fait par tily_review_reply.";

    private const string ReplyDescription =
        "Répond à une remarque de revue (identifiant donné par tily_review_remarks ou par le message de revue) en disant ce que vous avez fait. "
        + "Dans la revue de l’utilisateur, la remarque apparaît alors « traitée par Claude » avec votre réponse ; c’est lui qui la résout.";

    private const string SuggestDescription =
        "Propose une suggestion de relecture dans la revue de branche de l’utilisateur, quand vous êtes le relecteur Claude lancé par « Faire relire par Claude ». "
        + "La suggestion apparaît dans ses remarques ; il la garde (elle devient sa remarque, envoyée au Claude de la tâche) ou l’écarte. "
        + "Une suggestion par problème réel, sur la ligne concernée de la nouvelle version du fichier.";

    public static IEnumerable<McpServerTool> Tools() =>
    [
        McpServerTool.Create((Func<string?, CancellationToken, Task<CallToolResult>>)RemarksAsync, new McpServerToolCreateOptions
        {
            Name = "tily_review_remarks",
            Title = "Remarques de revue",
            Description = RemarksDescription,
            ReadOnly = true,
            Idempotent = true,
            Destructive = false,
            OpenWorld = false
        }),
        McpServerTool.Create((Func<string, string, string?, CancellationToken, Task<CallToolResult>>)ReplyAsync, new McpServerToolCreateOptions
        {
            Name = "tily_review_reply",
            Title = "Répondre à une remarque",
            Description = ReplyDescription,
            ReadOnly = false,
            Idempotent = true,
            Destructive = false,
            OpenWorld = false
        }),
        McpServerTool.Create((Func<string, int, string, int?, string?, CancellationToken, Task<CallToolResult>>)SuggestAsync, new McpServerToolCreateOptions
        {
            Name = "tily_review_suggest",
            Title = "Suggérer une remarque de relecture",
            Description = SuggestDescription,
            ReadOnly = false,
            Idempotent = false,
            Destructive = false,
            OpenWorld = false
        })
    ];

    private static string Folder(string? path) =>
        McpFolder.Resolve(path, Environment.CurrentDirectory) ?? Environment.CurrentDirectory;

    private static Task<CallToolResult> RemarksAsync(
        [Description("Dossier du dépôt ; par défaut, votre dossier courant.")] string? path = null,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpReview.Remarks, () => new JsonObject { ["path"] = Folder(path) }, token);

    private static Task<CallToolResult> SuggestAsync(
        [Description("Fichier visé, relatif à la racine du dépôt (par exemple src/app.ts).")] string file,
        [Description("Première ligne visée, dans la nouvelle version du fichier.")] int line,
        [Description("Le problème et la correction proposée, en une ou quelques phrases.")] string text,
        [Description("Dernière ligne visée, si la suggestion porte sur plusieurs lignes.")] int? endLine = null,
        [Description("Dossier du dépôt ; par défaut, votre dossier courant.")] string? path = null,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpReview.Suggest, () => new JsonObject
        {
            ["path"] = Folder(path),
            ["file"] = string.IsNullOrWhiteSpace(file) ? throw new InvalidOperationException("Indiquez le fichier visé.") : file,
            ["line"] = line,
            ["endLine"] = endLine ?? 0,
            ["text"] = string.IsNullOrWhiteSpace(text) ? throw new InvalidOperationException("Indiquez le texte de la suggestion.") : text
        }, token);

    private static Task<CallToolResult> ReplyAsync(
        [Description("Identifiant de la remarque.")] string id,
        [Description("Ce que vous avez fait pour cette remarque, en une ou quelques phrases.")] string reply,
        [Description("Dossier du dépôt ; par défaut, votre dossier courant.")] string? path = null,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpReview.Reply, () => new JsonObject
        {
            ["path"] = Folder(path),
            ["id"] = McpActions.Name(id) ?? throw new InvalidOperationException("Indiquez l’identifiant de la remarque."),
            ["reply"] = string.IsNullOrWhiteSpace(reply) ? throw new InvalidOperationException("Indiquez ce que vous avez fait pour cette remarque.") : reply
        }, token);
}
