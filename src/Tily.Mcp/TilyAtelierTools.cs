using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Tily.Core.Mcp;

namespace Tily.Mcp;

internal static class TilyAtelierTools
{
    private const string Scope = "Réservé aux panes d’une mission de l’Atelier de Tily (le chef d’orchestre et ses agents). ";
    private const string AgentName = "Nom de l’agent, tel que donné à tily_agent_start.";

    private const string MissionDescription =
        Scope + "Mission de votre pane : titre, objectif, type, autonomie, dossier de la mission, dossier des résultats, "
        + "et ses agents avec leur pane, leur état (working, waiting, done, error, unknown), leur question en attente et le résumé de leur dernier tour.";

    private const string AgentStartDescription =
        Scope + "Lance un agent de la mission : un Claude Code sans terminal, dans le dossier de la mission, avec la même autonomie, "
        + "qui reçoit sa consigne en premier message. Donnez-lui un nom court et une consigne complète et autonome : il ne voit ni votre conversation ni les autres agents. "
        + "Tily lui crée un dossier dans agents\\ et note son lancement au journal. Suivez-le ensuite avec tily_agent_wait.";

    private const string AgentsDescription =
        Scope + "Agents de la mission et leur état : working (au travail), waiting (attend une réponse ou une autorisation : la question est dans message), "
        + "done (tour terminé : son résumé est dans summary), error, starting (consigne pas encore remise), unknown (Claude Code pas encore prêt).";

    private const string AgentMessageDescription =
        Scope + "Envoie un message à un agent de la mission, comme si vous l’aviez écrit dans sa conversation : réponse à sa question, précision, nouvelle consigne. "
        + "Un agent au travail le lira à la fin de son action en cours.";

    private const string AgentWaitDescription =
        Scope + "Attend qu’un agent de la mission ait fini son tour, pose une question ou échoue, et rend l’état de tous les agents attendus avec leurs résumés. "
        + "Par défaut, rend la main dès que l’un d’eux n’est plus au travail ; all attend qu’aucun ne le soit. "
        + "Un agent qui attend déjà une réponse ou a déjà fini compte aussitôt : ne listez que ceux dont vous attendez du nouveau. Préférez cet outil à un sleep.";

    private const string AgentStopDescription =
        Scope + "Arrête un agent de la mission : sa conversation est arrêtée, son dossier et ce qu’il a produit restent. L’arrêt est noté au journal.";

    private const string MissionDoneDescription =
        Scope + "Déclare la mission terminée avec un résumé de ce qu’elle a produit et où le trouver. "
        + "Tily l’affiche dans l’écran Atelier, le note au journal et prévient l’utilisateur. Les terminaux restent ouverts.";

    private const string TaskStepDescription =
        "Coche (ou décoche) une étape de la tâche de votre workspace : les étapes sont celles de votre plan validé, numérotées à partir de 1. "
        + "Cochez chaque étape dès qu’elle est terminée ; l’utilisateur suit l’avancement dans la vue Tâche et son feu vert.";

    private const string LotProposeDescription =
        "Propose le lot de tâches d’un besoin, quand vous êtes le planificateur lancé par « Découper un besoin » dans Tily. "
        + "tasks est un tableau JSON de 2 à 12 tâches, dans l’ordre : [{\"title\": \"titre court\", \"brief\": \"ce qu’un Claude doit faire, seul dans son worktree\", \"after\": [numéros des tâches dont elle dépend, à partir de 1], \"zones\": [\"modules ou dossiers touchés\"]}]. "
        + "Une tâche ne dépend que de tâches placées avant elle. L’utilisateur relit le lot, en vagues, avant tout démarrage ; un nouvel appel remplace la proposition.";

    public static IEnumerable<McpServerTool> Tools() =>
    [
        McpServerTool.Create((Func<CancellationToken, Task<CallToolResult>>)MissionAsync, Options("tily_mission", "Mission de l’Atelier", MissionDescription, readOnly: true)),
        McpServerTool.Create((Func<string, string, CancellationToken, Task<CallToolResult>>)AgentStartAsync, Options("tily_agent_start", "Lancer un agent", AgentStartDescription, readOnly: false)),
        McpServerTool.Create((Func<CancellationToken, Task<CallToolResult>>)AgentsAsync, Options("tily_agents", "Agents de la mission", AgentsDescription, readOnly: true)),
        McpServerTool.Create((Func<string, string, CancellationToken, Task<CallToolResult>>)AgentMessageAsync, Options("tily_agent_message", "Écrire à un agent", AgentMessageDescription, readOnly: false)),
        McpServerTool.Create((Func<string?, bool, int, CancellationToken, Task<CallToolResult>>)AgentWaitAsync, Options("tily_agent_wait", "Attendre des agents", AgentWaitDescription, readOnly: true)),
        McpServerTool.Create((Func<string, CancellationToken, Task<CallToolResult>>)AgentStopAsync, Options("tily_agent_stop", "Arrêter un agent", AgentStopDescription, readOnly: false)),
        McpServerTool.Create((Func<string, CancellationToken, Task<CallToolResult>>)MissionDoneAsync, Options("tily_mission_done", "Terminer la mission", MissionDoneDescription, readOnly: false)),
        McpServerTool.Create((Func<int, bool, CancellationToken, Task<CallToolResult>>)TaskStepAsync, Options("tily_task_step", "Cocher une étape de la tâche", TaskStepDescription, readOnly: false)),
        McpServerTool.Create((Func<string, CancellationToken, Task<CallToolResult>>)LotProposeAsync, Options("tily_lot_propose", "Proposer un lot de tâches", LotProposeDescription, readOnly: false))
    ];

    private static McpServerToolCreateOptions Options(string name, string title, string description, bool readOnly) => new()
    {
        Name = name,
        Title = title,
        Description = description,
        ReadOnly = readOnly,
        Idempotent = readOnly,
        Destructive = false,
        OpenWorld = false
    };

    private static string Required(string? value, string message) =>
        string.IsNullOrWhiteSpace(value) ? throw new InvalidOperationException(message) : value.Trim();

    private static Task<CallToolResult> MissionAsync(CancellationToken token = default) =>
        TilyConnection.CallAsync(McpAtelier.Mission, null, token);

    private static Task<CallToolResult> AgentStartAsync(
        [Description("Nom court de l’agent, affiché dans l’onglet de sa conversation (par exemple « Europe » ou « Tests »).")] string name,
        [Description("Consigne complète de l’agent : ce qu’il doit faire, rendre, et où déposer ses livrables.")] string brief,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpAtelier.AgentStart, () => new JsonObject
        {
            ["name"] = Required(name, "Donnez un nom à l’agent."),
            ["brief"] = Required(brief, "Donnez une consigne à l’agent.")
        }, token);

    private static Task<CallToolResult> AgentsAsync(CancellationToken token = default) =>
        TilyConnection.CallAsync(McpAtelier.Agents, null, token);

    private static Task<CallToolResult> AgentMessageAsync(
        [Description(AgentName)] string agent,
        [Description("Message à envoyer à l’agent.")] string message,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpAtelier.AgentMessage, () => new JsonObject
        {
            ["agent"] = Required(agent, "Indiquez l’agent visé."),
            ["message"] = Required(message, "Indiquez le message à envoyer.")
        }, token);

    private static Task<CallToolResult> AgentWaitAsync(
        [Description("Noms des agents attendus, séparés par des virgules ; absent : tous les agents de la mission.")] string? agents = null,
        [Description("Attendre qu’aucun des agents attendus ne soit plus au travail, au lieu du premier.")] bool all = false,
        [Description("Délai maximal d’attente en secondes, de 1 à 1800.")] int timeoutSeconds = McpAtelier.DefaultWaitSeconds,
        CancellationToken token = default) =>
        TilyConnection.CallAsync(McpAtelier.AgentWait, new JsonObject { ["agents"] = agents, ["all"] = all, [McpAtelier.TimeoutArgument] = McpAtelier.WaitSeconds(timeoutSeconds) }, token);

    private static Task<CallToolResult> AgentStopAsync(
        [Description(AgentName)] string agent,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpAtelier.AgentStop, () => new JsonObject { ["agent"] = Required(agent, "Indiquez l’agent à arrêter.") }, token);

    private static Task<CallToolResult> LotProposeAsync(
        [Description("Tableau JSON des tâches du lot.")] string tasks,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpAtelier.LotPropose, () => new JsonObject { ["tasks"] = Required(tasks, "Donnez les tâches du lot en JSON.") }, token);

    private static Task<CallToolResult> TaskStepAsync(
        [Description("Numéro de l’étape dans le plan validé, à partir de 1.")] int step,
        [Description("true pour cocher l’étape terminée, false pour la décocher.")] bool done = true,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpAtelier.TaskStep, () => new JsonObject { ["step"] = step, ["done"] = done }, token);

    private static Task<CallToolResult> MissionDoneAsync(
        [Description("Résumé de ce que la mission a produit et où le trouver.")] string summary,
        CancellationToken token = default) =>
        TilyConnection.CallCheckedAsync(McpAtelier.MissionDone, () => new JsonObject { ["summary"] = Required(summary, "Donnez un résumé de la mission.") }, token);
}
