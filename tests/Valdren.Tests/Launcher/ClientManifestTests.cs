using Valdren.Launcher.Core.Update;

namespace Valdren.Tests.Launcher;

public class ClientManifestTests
{
    private const string HashA = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string HashB = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    private static string Manifest(string files, string extra = "") => $$"""
        {"formato": 1, "versao": "0.2.0", "protocolo": 21{{extra}}, "arquivos": [{{files}}]}
        """;

    private static string File(string path, long size = 10, string hash = HashA) =>
        $$"""{"caminho": "{{path.Replace("\\", "\\\\", StringComparison.Ordinal)}}", "tamanho": {{size}}, "sha256": "{{hash}}"}""";

    [Fact]
    public void ValidManifest_WithoutSignature_IsRead()
    {
        var json = Manifest(File("Valdren.exe", 100) + "," + File("data/Valdren.pck", 2048, HashB));

        Assert.True(ClientManifest.TryParse(json, out var manifest, out var error), error);

        Assert.Equal("0.2.0", manifest!.Version);
        Assert.Equal(21, manifest.Protocol);
        Assert.Null(manifest.Signature);
        Assert.Equal(
            [new ManifestFile("Valdren.exe", 100, HashA), new ManifestFile("data/Valdren.pck", 2048, HashB)],
            manifest.Files);
    }

    [Fact]
    public void ValidManifest_WithSignature_IsReadAndSignatureKept()
    {
        var json = Manifest(File("Valdren.exe"), ", \"assinatura\": \"reservada\"");

        Assert.True(ClientManifest.TryParse(json, out var manifest, out _));

        Assert.Equal("reservada", manifest!.Signature);
    }

    [Fact]
    public void EmptyFileList_IsValid()
    {
        Assert.True(ClientManifest.TryParse(Manifest(string.Empty), out var manifest, out _));
        Assert.Empty(manifest!.Files);
    }

    [Fact]
    public void ToJson_RoundTrips()
    {
        var original = new ClientManifest("1.0.0", 7, [new ManifestFile("a/b.txt", 3, HashA)], "x");

        Assert.True(ClientManifest.TryParse(original.ToJson(), out var read, out _));

        Assert.Equal(original.Version, read!.Version);
        Assert.Equal(original.Protocol, read.Protocol);
        Assert.Equal(original.Signature, read.Signature);
        Assert.Equal(original.Files, read.Files);
    }

    [Theory]
    [InlineData("../fora.txt")]
    [InlineData("data/../../fora.txt")]
    [InlineData("data/./x.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("C:/Windows/x.dll")]
    [InlineData("c:x.dll")]
    [InlineData("data\\x.txt")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("data//x.txt")]
    [InlineData("data/")]
    [InlineData(".valdren-update/x.txt")]
    [InlineData("valdren-manifesto-local.json")]
    [InlineData("data/x.txt.")]
    [InlineData("data./x.txt")]
    [InlineData("data/x.txt ")]
    [InlineData("data /x.txt")]
    [InlineData("CON")]
    [InlineData("con.txt")]
    [InlineData("data/PRN.log")]
    [InlineData("aux/x.txt")]
    [InlineData("NUL")]
    [InlineData("COM1")]
    [InlineData("data/com9.dll")]
    [InlineData("LPT1.txt")]
    [InlineData("lpt9")]
    public void DangerousPath_RejectsWholeManifest(string path)
    {
        var json = Manifest(File("Valdren.exe") + "," + File(path));

        Assert.False(ClientManifest.TryParse(json, out var manifest, out var error));
        Assert.Null(manifest);
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Theory]
    [InlineData("console.txt")]
    [InlineData("COM0")]
    [InlineData("COM10.txt")]
    [InlineData("LPT.txt")]
    [InlineData("data/nula.txt")]
    [InlineData(".config/x.txt")]
    public void NamesSimilarToReserved_AreAccepted(string path)
    {
        Assert.True(ClientManifest.IsSafeRelativePath(path));
    }

    [Fact]
    public void DuplicatePath_IsRejected()
    {
        Assert.False(ClientManifest.TryParse(Manifest(File("a.txt") + "," + File("a.txt", 5)), out _, out _));
        Assert.False(ClientManifest.TryParse(Manifest(File("a.txt") + "," + File("A.TXT")), out _, out _));
    }

    [Fact]
    public void FileAndFolderWithSameName_AreRejected()
    {
        Assert.False(ClientManifest.TryParse(Manifest(File("data") + "," + File("data/x.txt")), out _, out _));
    }

    [Theory]
    [InlineData("0123")]
    [InlineData("0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("g123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef00")]
    public void InvalidHash_IsRejected(string hash)
    {
        Assert.False(ClientManifest.TryParse(Manifest(File("a.txt", 1, hash)), out _, out _));
    }

    [Fact]
    public void NegativeSize_IsRejected()
    {
        Assert.False(ClientManifest.TryParse(Manifest(File("a.txt", -1)), out _, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("{\"formato\": 1")]
    [InlineData("[]")]
    [InlineData("{\"formato\": 2, \"versao\": \"1\", \"protocolo\": 1, \"arquivos\": []}")]
    [InlineData("{\"formato\": 1, \"versao\": \"\", \"protocolo\": 1, \"arquivos\": []}")]
    [InlineData("{\"formato\": 1, \"versao\": \"1\", \"protocolo\": 0, \"arquivos\": []}")]
    [InlineData("{\"formato\": 1, \"versao\": \"1\", \"protocolo\": 1}")]
    [InlineData("{\"formato\": 1, \"versao\": \"1\", \"protocolo\": 1, \"arquivos\": [\"x\"]}")]
    [InlineData("{\"formato\": 1, \"versao\": \"1\", \"protocolo\": 1, \"assinatura\": 5, \"arquivos\": []}")]
    public void InvalidDocument_IsRejected(string? json)
    {
        Assert.False(ClientManifest.TryParse(json, out var manifest, out _));
        Assert.Null(manifest);
    }
}
