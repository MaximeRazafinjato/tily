using Tily.Core.Atelier;
using Xunit;

namespace Tily.Core.Tests.Atelier;

public sealed class TaskTemplatesTests : IDisposable
{
    private readonly string _repository = Path.Combine(Path.GetTempPath(), "tily-modeles-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Parse_WhenHeadingAndPlanMarker_ThenTitleBriefAndPlanFirst()
    {
        var template = TaskTemplates.Parse("migration", "# Migration de base\n<!-- plan d’abord -->\n\nAjoute la migration et teste-la.\n");

        Assert.Equal(("projet:migration", "Migration de base", "Ajoute la migration et teste-la.", true), (template!.Id, template.Title, template.Brief, template.PlanFirst));
    }

    [Fact]
    public void Parse_WhenNoHeading_ThenTitleFromFileName()
    {
        var template = TaskTemplates.Parse("corriger-sentry", "Corrige l’erreur Sentry collée ici.");

        Assert.Equal(("Corriger sentry", false), (template!.Title, template.PlanFirst));
    }

    [Fact]
    public void Parse_WhenEmptyBrief_ThenNoTemplate()
    {
        Assert.Null(TaskTemplates.Parse("vide", "# Titre seul\n"));
    }

    [Fact]
    public void For_WhenRepositoryHasTemplates_ThenProjectOnesFirstThenTily()
    {
        Directory.CreateDirectory(Path.Combine(_repository, ".tily", "modeles"));
        File.WriteAllText(Path.Combine(_repository, ".tily", "modeles", "b-revue.md"), "# Revue d’accessibilité\nVérifie les contrastes.");
        File.WriteAllText(Path.Combine(_repository, ".tily", "modeles", "a-deps.md"), "# Dépendances front\nMets à jour pnpm.");
        File.WriteAllText(Path.Combine(_repository, ".tily", "modeles", "notes.txt"), "pas un modèle");

        var templates = TaskTemplates.For(_repository);

        Assert.Equal("Dépendances front,Revue d’accessibilité,Mise à jour des dépendances,Corriger une erreur,Revue de sécurité", string.Join(",", templates.Select(template => template.Title)));
    }

    [Fact]
    public void For_WhenNoRepository_ThenTilyTemplatesOnly()
    {
        Assert.Equal(3, TaskTemplates.For(null).Count);
    }

    public void Dispose()
    {
        if (Directory.Exists(_repository))
        {
            Directory.Delete(_repository, true);
        }
    }
}
