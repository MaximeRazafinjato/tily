using Tily.Core.Browser;
using Xunit;

namespace Tily.Core.Tests.Browser;

public sealed class DownloadPolicyTests
{
    [Theory]
    [InlineData("setup.exe")]
    [InlineData("SETUP.EXE")]
    [InlineData("installer.msi")]
    [InlineData("script.ps1")]
    [InlineData("raccourci.lnk")]
    [InlineData("page.hta")]
    [InlineData("disque.iso")]
    [InlineData("tableur.xlam")]
    [InlineData("lien.appref-ms")]
    [InlineData("reglage.settingcontent-ms")]
    [InlineData("facture.pdf.exe")]
    [InlineData("setup.exe.")]
    [InlineData("setup.exe . .")]
    [InlineData(@"C:\Users\moi\Downloads\setup.exe")]
    [InlineData("notes.txt:cache.exe")]
    [InlineData("correctif.msp")]
    [InlineData("transformation.mst")]
    [InlineData("diagnostic.diagcab")]
    [InlineData("paquet.appinstaller")]
    [InlineData("recherche.searchconnector-ms")]
    [InlineData("format.ps1xml")]
    [InlineData("console.psc1")]
    [InlineData("script.ws")]
    [InlineData("composant.wsc")]
    [InlineData("scriptlet.sct")]
    [InlineData("macro.vb")]
    [InlineData("raccourci.shb")]
    [InlineData("fragment.shs")]
    [InlineData("site.website")]
    [InlineData("controle.ocx")]
    public void IsBlocked_WhenLastExtensionIsExecutable_ThenBlocked(string fileName)
    {
        var blocked = DownloadPolicy.IsBlocked(fileName);

        Assert.True(blocked, $"« {fileName} » devrait être bloqué.");
    }

    [Theory]
    [InlineData("archive.zip")]
    [InlineData("rapport.pdf")]
    [InlineData("setup.exe.pdf")]
    [InlineData("LICENSE")]
    [InlineData("image.PNG")]
    [InlineData("exe")]
    [InlineData(@"C:\Users\moi\Downloads\données.csv")]
    [InlineData("")]
    [InlineData(null)]
    public void IsBlocked_WhenLastExtensionIsNotExecutableOrMissing_ThenAccepted(string? fileName)
    {
        var blocked = DownloadPolicy.IsBlocked(fileName);

        Assert.False(blocked, $"« {fileName} » devrait être accepté.");
    }

    [Theory]
    [InlineData("https://example.com/fichiers/a.zip", "example.com")]
    [InlineData("http://localhost:5173/a.zip", "localhost:5173")]
    [InlineData("https://bücher.example/a.zip", "xn--bcher-kva.example")]
    [InlineData("blob:https://example.com/0f8e7c1a", "example.com")]
    public void HostOf_WhenWebAddress_ThenHostWithExplicitPort(string url, string expected)
    {
        var host = DownloadPolicy.HostOf(url);

        Assert.Equal(expected, host);
    }

    [Theory]
    [InlineData("data:text/plain,bonjour")]
    [InlineData("file:///C:/Rapports/a.zip")]
    [InlineData("about:blank")]
    [InlineData("pas une adresse")]
    [InlineData("")]
    [InlineData(null)]
    public void HostOf_WhenNotWebAddress_ThenNull(string? url)
    {
        var host = DownloadPolicy.HostOf(url);

        Assert.Null(host);
    }
}
