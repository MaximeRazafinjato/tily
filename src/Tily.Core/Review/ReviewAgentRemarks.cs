using Tily.Core.Git;

namespace Tily.Core.Review;

public sealed record ReviewAgentRemarkModel(string Id, string Path, int Line, int EndLine, string Text, IReadOnlyList<string> Lines, string? Reply);

public sealed record ReviewAgentRemarksModel(string Root, string? Branch, IReadOnlyList<ReviewAgentRemarkModel> Remarks, string Hint);

public sealed class ReviewAgentRemarks
{
    private const string NoRemark = "Aucune remarque de revue envoyée pour cette branche.";
    private const string ReplyHint = "Une fois une remarque traitée, dites ce que vous avez fait par tily_review_reply avec son identifiant.";
    private const int MaxPendingSuggestions = 30;
    private const string TooManySuggestions = "Trop de suggestions attendent déjà l’utilisateur : il doit en garder ou en écarter avant d’en recevoir d’autres.";
    private const string NotWaiting = "Cette remarque n’attend pas de réponse : elle est encore en brouillon ou déjà résolue.";

    private readonly GitRunner _runner;
    private readonly ReviewStateRepository _states;

    public ReviewAgentRemarks(GitRunner runner, ReviewStateRepository states)
    {
        _runner = runner;
        _states = states;
    }

    public ReviewAgentRemarksModel List(string folder)
    {
        var (root, branch, state) = Load(folder);
        var remarks = state.Comments
            .Where(comment => comment.Status == ReviewCommentStatus.Sent)
            .Select(comment => ReviewComments.Follow(comment, root))
            .Select(Remark)
            .ToList();
        return new ReviewAgentRemarksModel(root, branch, remarks, remarks.Count == 0 ? NoRemark : ReplyHint);
    }

    public ReviewAgentRemarkModel Reply(string folder, string? id, string? reply)
    {
        var text = ReviewComments.RequireReply(reply);
        var (root, _, state) = Load(folder);
        var comment = state.Comments.FirstOrDefault(candidate => candidate.Id == id) ?? throw new ReviewException($"Remarque « {id} » introuvable : les identifiants viennent de tily_review_remarks.");
        if (comment.Status != ReviewCommentStatus.Sent)
        {
            throw new ReviewException(NotWaiting);
        }

        var answered = comment with { Reply = text, RepliedAtUtc = DateTime.UtcNow };
        _states.Save(state with { Comments = state.Comments.Select(candidate => candidate.Id == comment.Id ? answered : candidate).ToList() });
        return Remark(ReviewComments.Follow(answered, root));
    }

    public ReviewAgentRemarkModel Suggest(string folder, string? path, int line, int endLine, string? text)
    {
        var body = ReviewComments.RequireText(text);
        var (first, last) = ReviewComments.RequireRange(line, endLine);
        var file = GitNames.RequireRelativePath(path).Replace('\\', '/');
        var (root, _, state) = Load(folder);
        if (!File.Exists(Path.Combine(root, file)))
        {
            throw new ReviewException($"Fichier « {file} » introuvable dans le dépôt : donnez un chemin relatif à sa racine.");
        }

        if (state.Comments.Count(comment => comment.Status == ReviewCommentStatus.Suggested) >= MaxPendingSuggestions)
        {
            throw new ReviewException(TooManySuggestions);
        }

        var suggestion = new ReviewCommentModel(Guid.NewGuid().ToString("N")[..12], file, first, last, body, ReviewCommentStatus.Suggested, DateTime.UtcNow) { Anchor = ReviewComments.AnchorOf(root, file, first, last) };
        _states.Save(state with { Comments = [.. state.Comments, suggestion] });
        return Remark(suggestion);
    }

    public string RootOf(string folder) => GitRepository.Open(_runner, folder).Root;

    private (string Root, string? Branch, ReviewStateModel State) Load(string folder)
    {
        var repository = GitRepository.Open(_runner, folder);
        var branch = repository.CurrentBranch();
        return (repository.Root, branch, _states.Load(repository.Root, branch));
    }

    private static ReviewAgentRemarkModel Remark(ReviewCommentModel comment) =>
        new(comment.Id, comment.Path, comment.Line, comment.EndLine, comment.Text, comment.Anchor, comment.Reply);
}
