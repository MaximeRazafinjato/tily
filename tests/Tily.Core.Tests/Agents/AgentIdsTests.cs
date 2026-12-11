using Tily.Core.Agents;
using Xunit;

namespace Tily.Core.Tests.Agents;

public sealed class AgentIdsTests
{
    [Fact]
    public void IsValid_WhenHundredTwentyEightCharacters_ThenTrue()
    {
        var id = new string('a', AgentIds.MaxLength);

        var valid = AgentIds.IsValid(id);

        Assert.True(valid);
    }

    [Fact]
    public void IsValid_WhenHundredTwentyNineCharacters_ThenFalse()
    {
        var id = new string('a', AgentIds.MaxLength + 1);

        var valid = AgentIds.IsValid(id);

        Assert.False(valid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("agent\0x")]
    [InlineData("..\\..\\x")]
    [InlineData("agent:flux")]
    [InlineData("agent id")]
    [InlineData("agenté")]
    public void IsValid_WhenForbiddenCharacter_ThenFalse(string? id)
    {
        var valid = AgentIds.IsValid(id);

        Assert.False(valid);
    }

    [Fact]
    public void Require_WhenInvalid_ThenThrowsInFrench()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => AgentIds.Require("..\\victime"));

        Assert.Equal("Identifiant de sous-agent invalide.", exception.Message);
    }
}
