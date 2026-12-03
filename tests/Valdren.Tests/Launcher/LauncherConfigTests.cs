using Valdren.Launcher.Core;
using Valdren.Shared;

namespace Valdren.Tests.Launcher;

public sealed class LauncherConfigTests : IDisposable
{
    private readonly TempDirectory _data = new();

    public void Dispose() => _data.Dispose();

    private static string ShippedConfigPath =>
        Path.Combine(RepoPaths.Root, "src", "Valdren.Launcher", LauncherConfig.FileName);

    private string Write(string contents)
    {
        var path = Path.Combine(_data.Path, LauncherConfig.FileName);
        File.WriteAllText(path, contents);
        return path;
    }

    [Fact]
    public void ShippedConfig_IsProvisionalWithEmptyNewsUrlAndNoLinks()
    {
        var config = LauncherConfig.Load(ShippedConfigPath);

        Assert.True(config.Provisional);
        Assert.Equal(string.Empty, config.NewsUrl);
        Assert.Equal("127.0.0.1", config.Host);
        Assert.Equal(7700, config.Port);
        Assert.Equal(TimeSpan.FromSeconds(3), config.StatusTimeout);
        Assert.Equal(TimeSpan.FromSeconds(5), config.NewsTimeout);
        Assert.Empty(config.ValidLinks);
    }

    [Fact]
    public void ShippedConfig_HasUpdateFieldsWithEmptyUrls()
    {
        var config = LauncherConfig.Load(ShippedConfigPath);
        var text = File.ReadAllText(ShippedConfigPath);

        Assert.Contains("\"atualizacaoUrl\"", text, StringComparison.Ordinal);
        Assert.Contains("\"launcherAtualizacaoUrl\"", text, StringComparison.Ordinal);
        Assert.Equal(string.Empty, config.ClientUpdateUrl);
        Assert.Equal(string.Empty, config.LauncherUpdateUrl);
        Assert.False(config.ClientUpdateEnabled);
        Assert.False(config.LauncherUpdateEnabled);
        Assert.Equal(TimeSpan.FromSeconds(30), config.DownloadTimeout);
        Assert.Equal(512L * 1024 * 1024, config.MaxFileBytes);
        Assert.Equal(3, config.DownloadAttempts);
    }

    [Fact]
    public void UpdateFields_AreRead()
    {
        var config = LauncherConfig.Load(Write("""
            {"atualizacaoUrl": " https://exemplo.com/cliente/ ",
             "launcherAtualizacaoUrl": "https://github.com/exemplo/valdren-dist",
             "tempoLimiteDownloadMs": 1000, "tamanhoMaximoArquivoMb": 10, "tentativasDownload": 5}
            """));

        Assert.Equal("https://exemplo.com/cliente/", config.ClientUpdateUrl);
        Assert.True(config.ClientUpdateEnabled);
        Assert.True(config.LauncherUpdateEnabled);
        Assert.Equal(TimeSpan.FromSeconds(1), config.DownloadTimeout);
        Assert.Equal(10L * 1024 * 1024, config.MaxFileBytes);
        Assert.Equal(5, config.DownloadAttempts);
    }

    [Theory]
    [InlineData("http://exemplo.com/cliente/")]
    [InlineData("file:///c:/jogo")]
    [InlineData("exemplo.com")]
    [InlineData("")]
    public void NonHttpsUpdateUrls_DisableUpdates(string url)
    {
        var config = LauncherConfig.Load(Write($$"""
            {"atualizacaoUrl": "{{url}}", "launcherAtualizacaoUrl": "{{url}}"}
            """));

        Assert.False(config.ClientUpdateEnabled);
        Assert.False(config.LauncherUpdateEnabled);
    }

    [Fact]
    public void InvalidUpdateValues_FallBackToDefaults()
    {
        var config = LauncherConfig.Load(Write("""
            {"atualizacaoUrl": null, "launcherAtualizacaoUrl": null,
             "tempoLimiteDownloadMs": 0, "tamanhoMaximoArquivoMb": -1, "tentativasDownload": 0}
            """));

        Assert.Equal(string.Empty, config.ClientUpdateUrl);
        Assert.Equal(string.Empty, config.LauncherUpdateUrl);
        Assert.Equal(LauncherConfig.DefaultDownloadTimeoutMs, config.DownloadTimeoutMs);
        Assert.Equal(LauncherConfig.DefaultMaxFileSizeMb, config.MaxFileSizeMb);
        Assert.Equal(LauncherConfig.DefaultDownloadAttempts, config.DownloadAttempts);
    }

    [Fact]
    public void MissingOrInvalidFile_ReturnsDefaults()
    {
        var missing = LauncherConfig.Load(Path.Combine(_data.Path, "nao-existe.json"));
        var invalid = LauncherConfig.Load(Write("{ quebrado"));

        foreach (var config in new[] { missing, invalid })
        {
            Assert.Equal(LauncherConfig.DefaultHost, config.Host);
            Assert.Equal(LauncherConfig.DefaultPort, config.Port);
            Assert.Equal(string.Empty, config.NewsUrl);
            Assert.Empty(config.Links);
        }
    }

    [Fact]
    public void InvalidValues_FallBackToDefaults()
    {
        var config = LauncherConfig.Load(Write("""
            {"servidorHost": " ", "servidorPorta": 70000, "tempoLimiteStatusMs": 0, "tempoLimiteNoticiasMs": -5}
            """));

        Assert.Equal(LauncherConfig.DefaultHost, config.Host);
        Assert.Equal(LauncherConfig.DefaultPort, config.Port);
        Assert.Equal(TimeSpan.FromMilliseconds(LauncherConfig.DefaultStatusTimeoutMs), config.StatusTimeout);
        Assert.Equal(TimeSpan.FromMilliseconds(LauncherConfig.DefaultNewsTimeoutMs), config.NewsTimeout);
    }

    [Fact]
    public void ValidLinks_KeepsOnlyHttpsWithTitle()
    {
        var config = LauncherConfig.Load(Write("""
            {"links": [
              {"titulo": "Site", "url": "https://exemplo.com"},
              {"titulo": "Inseguro", "url": "http://exemplo.com"},
              {"titulo": "", "url": "https://exemplo.com/sem-titulo"},
              {"titulo": "Arquivo", "url": "file:///c:/x"}
            ]}
            """));

        var link = Assert.Single(config.ValidLinks);
        Assert.Equal("Site", link.Title);
    }

    [Theory]
    [InlineData("https://exemplo.com/a.json", true)]
    [InlineData("http://exemplo.com/a.json", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("exemplo.com", false)]
    [InlineData("javascript:alert(1)", false)]
    public void IsHttpsUrl(string? url, bool expected)
    {
        Assert.Equal(expected, LauncherConfig.IsHttpsUrl(url));
    }

    [Fact]
    public void ClientPath_DependsOnPlatform()
    {
        Assert.Equal(Path.Combine("pasta", "Valdren.exe"), ClientLocator.ClientPath("pasta", ClientPlatform.Windows));
        Assert.Equal(Path.Combine("pasta", "Valdren.app"), ClientLocator.ClientPath("pasta", ClientPlatform.MacOS));
        Assert.Null(ClientLocator.ClientPath("pasta", ClientPlatform.Unsupported));
        Assert.Null(ClientLocator.ClientPath(" ", ClientPlatform.Windows));
    }

    [Fact]
    public void ClientExists_ChecksTheGameFolder()
    {
        Assert.False(ClientLocator.ClientExists(_data.Path, ClientPlatform.Windows));
        Assert.False(ClientLocator.ClientExists(_data.Path, ClientPlatform.MacOS));

        File.WriteAllText(Path.Combine(_data.Path, "Valdren.exe"), string.Empty);
        Directory.CreateDirectory(Path.Combine(_data.Path, "Valdren.app"));

        Assert.True(ClientLocator.ClientExists(_data.Path, ClientPlatform.Windows));
        Assert.True(ClientLocator.ClientExists(_data.Path, ClientPlatform.MacOS));
        Assert.False(ClientLocator.ClientExists(_data.Path, ClientPlatform.Unsupported));
    }

    [Fact]
    public void InstalledProtocolVersion_UsesVersionFileWhenValid()
    {
        Assert.Equal(Protocol.Version, ClientLocator.InstalledProtocolVersion(_data.Path));

        var versionFile = Path.Combine(_data.Path, ClientLocator.VersionFileName);
        File.WriteAllText(versionFile, "{\"protocolo\": 19}");
        Assert.Equal(19, ClientLocator.InstalledProtocolVersion(_data.Path));

        File.WriteAllText(versionFile, "{\"protocolo\": \"dezenove\"}");
        Assert.Equal(Protocol.Version, ClientLocator.InstalledProtocolVersion(_data.Path));

        File.WriteAllText(versionFile, "lixo");
        Assert.Equal(Protocol.Version, ClientLocator.InstalledProtocolVersion(_data.Path));
    }
}
