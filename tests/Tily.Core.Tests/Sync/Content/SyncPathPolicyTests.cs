using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncPathPolicyTests
{
    private const string Home = @"C:\Users\test";

    private static readonly SyncPathContextModel Paths = new(Home, [@"D:\Code"], [], [@"D:\Code\tmp"], drive => drive is @"C:\" or @"D:\", _ => true);

    [Theory]
    [InlineData(@"D:\Code\tily")]
    [InlineData(@"D:\Code")]
    [InlineData(@"C:\")]
    [InlineData(@"D:\Code\projet accentué\é")]
    public void IsLexicallySafe_WhenFullLocalPath_ThenTrue(string path)
    {
        Assert.True(SyncPathPolicy.IsLexicallySafe(path));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("C:")]
    [InlineData("C:x")]
    [InlineData(@"C:x\y")]
    [InlineData("C:/x")]
    [InlineData(@"\\serveur\partage")]
    [InlineData("//serveur/partage")]
    [InlineData(@"\\?\UNC\serveur\partage")]
    [InlineData(@"\\.\C:\x")]
    [InlineData(@"\\?\C:\x")]
    [InlineData(@"relatif\x")]
    [InlineData(@"D:\Code\..\Windows")]
    [InlineData(@"D:\Code\.\x")]
    [InlineData(@"D:\Code\\x")]
    [InlineData(@"D:\Code\")]
    [InlineData(@"D:\Code\x ")]
    [InlineData(@"D:\Code\x.")]
    [InlineData(@"D:\Code\x:flux")]
    [InlineData(@"D:\Code\x*")]
    [InlineData(@"D:\Code\x?")]
    [InlineData("D:\\Code\\\"x\"")]
    [InlineData(@"D:\Code\<x>")]
    [InlineData(@"D:\Code\x|y")]
    [InlineData("D:\\Code\\x\u0000")]
    [InlineData("D:\\Code\\x\ny")]
    [InlineData("D:\\Code\\x\u202Ey")]
    [InlineData("D:\\Code\\x\u200By")]
    [InlineData(@"D:\Code\NUL")]
    [InlineData(@"D:\Code\con.txt")]
    [InlineData(@"D:\Code\COM1")]
    [InlineData(@"C:\PROGRA~1\x")]
    public void IsLexicallySafe_WhenUnsafe_ThenFalse(string? path)
    {
        Assert.False(SyncPathPolicy.IsLexicallySafe(path));
    }

    [Fact]
    public void IsLexicallySafe_WhenLongerThanMax_ThenFalse()
    {
        Assert.False(SyncPathPolicy.IsLexicallySafe(@"D:\" + new string('a', SyncPathPolicy.MaxLength)));
    }

    [Theory]
    [InlineData(@"\\serveur\partage", SyncPathPolicy.NetworkReason)]
    [InlineData("//serveur/partage", SyncPathPolicy.NetworkReason)]
    [InlineData(@"\\?\UNC\serveur\partage", SyncPathPolicy.NetworkReason)]
    [InlineData("C:x", SyncPathPolicy.InvalidReason)]
    [InlineData(@"Z:\Code", SyncPathPolicy.NotFixedReason)]
    [InlineData(@"D:\CodeX\x", SyncPathPolicy.OutsideRootsReason)]
    [InlineData(@"C:\Users", SyncPathPolicy.OutsideRootsReason)]
    [InlineData(@"D:\Code\tmp\x", SyncPathPolicy.ExcludedReason)]
    [InlineData(@"D:\Code\absent", SyncPathPolicy.MissingReason)]
    public void Check_WhenRefused_ThenHomeWithReason(string path, string reason)
    {
        var decision = SyncPathPolicy.Check(path, Context(existing: [@"D:\Code\tily", @"C:\Users\test"]));

        Assert.Equal((false, Home, reason), (decision.Accepted, decision.Path, decision.Reason));
    }

    [Theory]
    [InlineData(@"D:\Code\tily")]
    [InlineData(@"d:\code\TILY")]
    [InlineData(@"C:\Users\test")]
    [InlineData(@"E:\Approuvé\x")]
    public void Check_WhenUnderRootApprovedOrHome_ThenAccepted(string path)
    {
        var decision = SyncPathPolicy.Check(path, Context(existing: [path], fixedDrives: [@"C:\", @"D:\", @"E:\"]));

        Assert.Equal((true, path), (decision.Accepted, decision.Path));
    }

    [Fact]
    public void Check_WhenRefusedBeforeExistence_ThenDiskNeverQueried()
    {
        var queried = new List<string>();
        var context = Paths with
        {
            IsFixedDrive = drive => { queried.Add(drive); return false; },
            Exists = path => { queried.Add(path); return true; }
        };

        SyncPathPolicy.Check(@"\\serveur\partage", context);
        SyncPathPolicy.Check(@"Z:\Code", context);

        Assert.Equal(new[] { @"Z:\" }, queried);
    }

    [Fact]
    public void IsShareable_WhenUnderRoot_ThenTrueWithoutExistenceCheck()
    {
        var context = Paths with { Exists = _ => throw new InvalidOperationException("Accès disque inattendu.") };

        Assert.True(SyncPathPolicy.IsShareable(@"D:\Code\nouveau", context));
    }

    private static SyncPathContextModel Context(IReadOnlyCollection<string> existing, IReadOnlyCollection<string>? fixedDrives = null) =>
        Paths with
        {
            Approved = [@"E:\Approuvé"],
            IsFixedDrive = drive => (fixedDrives ?? [@"C:\", @"D:\"]).Contains(drive),
            Exists = path => existing.Contains(path)
        };
}
