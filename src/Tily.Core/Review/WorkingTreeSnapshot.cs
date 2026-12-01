using Tily.Core.Git;

namespace Tily.Core.Review;

public static class WorkingTreeSnapshot
{
    public const string EmptyTree = "4b825dc642cb6eb9a060e54bf8d69288fbee4904";

    private const string IndexVariable = "GIT_INDEX_FILE";
    private const string Failure = "Instantané de la copie de travail impossible.";

    public static string Take(GitRunner runner, GitRepository repository)
    {
        var index = Path.Combine(Path.GetTempPath(), "tily-index-" + Guid.NewGuid().ToString("N"));
        try
        {
            var current = Path.Combine(repository.Location.GitDirectory, "index");
            if (File.Exists(current))
            {
                File.Copy(current, index);
            }

            var isolated = runner.WithEnvironment(IndexVariable, index);
            GitRepository.Require(isolated.Run(repository.Root, ["add", "-A"]), Failure);
            return GitRepository.Require(isolated.Run(repository.Root, ["write-tree"]), Failure).Trim();
        }
        finally
        {
            File.Delete(index);
        }
    }
}
