using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncPassphrasePolicyTests
{
    private const string DeviceName = "PC-BUREAU";
    private const string Email = "camille.durand@example.com";

    [Fact]
    public void Problem_WhenSixDistinctWords_ThenAccepted()
    {
        var problem = SyncPassphrasePolicy.Problem("girafe lanterne moulin cerise baleine tambour", DeviceName, Email);

        Assert.Null(problem);
    }

    [Theory]
    [InlineData("MotDePasse2026!!")]
    [InlineData("girafe lanterne moulin cerise")]
    [InlineData("girafe girafe girafe moulin cerise baleine")]
    [InlineData("girafe lanterne girafe lanterne girafe tambour")]
    [InlineData("azerty lanterne moulin cerise baleine tambour")]
    [InlineData("girafe lanterne moulin cerise baleine 1234 tambour")]
    [InlineData("girafe lanterne moulin cerise baleine pc-bureau")]
    [InlineData("girafe lanterne moulin cerise baleine camille.durand")]
    [InlineData("le de la un girafe lanterne moulin cerise baleine")]
    public void Problem_WhenWeak_ThenFrenchReason(string phrase)
    {
        var problem = SyncPassphrasePolicy.Problem(phrase, DeviceName, Email);

        Assert.NotNull(problem);
        Assert.StartsWith("Phrase secrète trop faible : ", problem);
    }

    [Fact]
    public void Problem_WhenWordsSeparatedByDashes_ThenCounted()
    {
        var problem = SyncPassphrasePolicy.Problem("girafe-lanterne-moulin-cerise-baleine-tambour", DeviceName, null);

        Assert.Null(problem);
    }
}
