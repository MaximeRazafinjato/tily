using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Registry;

public sealed class SyncDeviceNamesTests
{
    [Theory]
    [InlineData("PC-BUREAU")]
    [InlineData("Portable de Camille")]
    [InlineData("Poste 🖥️")]
    public void IsValid_WhenPrintableName_ThenTrue(string name)
    {
        Assert.True(SyncDeviceNames.IsValid(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("PC\nBUREAU")]
    [InlineData("PC\u202EUAERUB")]
    [InlineData("PC\u200BBUREAU")]
    [InlineData("PC\uFEFF")]
    [InlineData("PC\u2028")]
    public void IsValid_WhenControlBidiZeroWidthOrLoneSurrogate_ThenFalse(string? name)
    {
        Assert.False(SyncDeviceNames.IsValid(name));
    }

    [Fact]
    public void IsValid_WhenLoneSurrogate_ThenFalse()
    {
        var name = "PC" + (char)0xD800;

        Assert.False(SyncDeviceNames.IsValid(name));
    }

    [Fact]
    public void IsValid_WhenLongerThanMax_ThenFalse()
    {
        Assert.False(SyncDeviceNames.IsValid(new string('a', SyncDeviceNames.MaxLength + 1)));
    }

    [Fact]
    public void AreDistinct_WhenSameNameOtherCase_ThenFalse()
    {
        Assert.False(SyncDeviceNames.AreDistinct(["Portable", "PORTABLE"]));
    }
}
