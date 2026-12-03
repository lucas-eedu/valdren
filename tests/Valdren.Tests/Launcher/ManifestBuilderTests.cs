using System.Security.Cryptography;
using System.Text;
using Valdren.Launcher.Core;
using Valdren.Launcher.Core.Update;

namespace Valdren.Tests.Launcher;

public sealed class ManifestBuilderTests : IDisposable
{
    private readonly TempDirectory _folder = new();

    public void Dispose() => _folder.Dispose();

    private void Write(string relative, string contents)
    {
        var path = Path.Combine(_folder.Path, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
    }

    private static string Sha(string contents) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(contents)));

    [Fact]
    public void Build_ListsFilesWithSizeAndHash_InStableOrder()
    {
        Write("Valdren.exe", "executavel");
        Write("data/z.pck", "pacote");
        Write("data/a.txt", "texto");
        Write("Leia-me.txt", "");

        var manifest = ManifestBuilder.Build(_folder.Path, "0.2.0", 21);

        Assert.Equal("0.2.0", manifest.Version);
        Assert.Equal(21, manifest.Protocol);
        Assert.Equal(
            [
                new ManifestFile("Leia-me.txt", 0, Sha("")),
                new ManifestFile("Valdren.exe", 10, Sha("executavel")),
                new ManifestFile("data/a.txt", 5, Sha("texto")),
                new ManifestFile("data/z.pck", 6, Sha("pacote")),
            ],
            manifest.Files);
    }

    [Fact]
    public void Build_IgnoresManifestsAndStagingFolder()
    {
        Write("Valdren.exe", "x");
        Write(ClientManifest.FileName, "{}");
        Write(ClientManifest.LocalFileName, "{}");
        Write(ClientManifest.StagingFolderName + "/arquivos/Valdren.exe", "y");

        var manifest = ManifestBuilder.Build(_folder.Path, "1", 1);

        Assert.Equal(["Valdren.exe"], manifest.Files.Select(file => file.Path));
    }

    [Fact]
    public void Publish_WritesVersionFileAndManifest_ReadableByLauncher()
    {
        Write("Valdren.exe", "executavel");
        Write("data/Valdren.pck", "pacote");

        var published = ManifestBuilder.Publish(_folder.Path, "0.3.0", 42);

        Assert.Equal(42, ClientLocator.InstalledProtocolVersion(_folder.Path));
        Assert.Contains(published.Files, file => file.Path == ClientLocator.VersionFileName);
        Assert.DoesNotContain(published.Files, file => file.Path == ClientManifest.FileName);

        var json = File.ReadAllText(Path.Combine(_folder.Path, ClientManifest.FileName));
        Assert.True(ClientManifest.TryParse(json, out var read, out var error), error);
        Assert.Equal("0.3.0", read!.Version);
        Assert.Equal(42, read.Protocol);
        Assert.Equal(published.Files, read.Files);

        // O manifesto bate com o que está na pasta.
        Assert.Equal(published.Files, ManifestBuilder.Build(_folder.Path, "0.3.0", 42).Files);
    }
}
