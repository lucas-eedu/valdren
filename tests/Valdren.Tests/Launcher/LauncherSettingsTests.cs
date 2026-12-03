using Valdren.Launcher.Core;

namespace Valdren.Tests.Launcher;

public sealed class LauncherSettingsTests : IDisposable
{
    private readonly TempDirectory _data = new();

    public void Dispose() => _data.Dispose();

    private string SettingsPath => LauncherSettings.PathIn(Path.Combine(_data.Path, "Valdren"));

    [Fact]
    public void SaveAndLoad_KeepsGameFolder()
    {
        var folder = Path.Combine(_data.Path, "Jogos", "Valdren com espaço");
        new LauncherSettings { GameFolder = folder }.Save(SettingsPath);

        var loaded = LauncherSettings.Load(SettingsPath);

        Assert.Equal(folder, loaded.GameFolder);
        Assert.False(File.Exists(SettingsPath + ".tmp"));
    }

    [Fact]
    public void MissingFile_ReturnsDefault()
    {
        var loaded = LauncherSettings.Load(SettingsPath);

        Assert.Null(loaded.GameFolder);
    }

    [Theory]
    [InlineData("isto não é json")]
    [InlineData("[1, 2]")]
    [InlineData("{\"pastaDoJogo\": 42}")]
    [InlineData("null")]
    [InlineData("{\"pastaDoJogo\": \"   \"}")]
    public void InvalidFile_ReturnsDefault(string contents)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, contents);

        var loaded = LauncherSettings.Load(SettingsPath);

        Assert.Null(loaded.GameFolder);
    }

    [Fact]
    public void DefaultDataDirectory_IsUnderApplicationData()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Valdren");

        Assert.Equal(expected, LauncherSettings.DefaultDataDirectory());
        Assert.Equal(Path.Combine(expected, "launcher.json"), LauncherSettings.PathIn(expected));
    }

    [Fact]
    public void DefaultGameFolder_CombinesValdrenAndJogo()
    {
        Assert.Equal(Path.Combine("X", "Valdren", "jogo"), LauncherSettings.DefaultGameFolder("X"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DefaultGameFolder_WithoutBase_ReturnsNull(string? localApplicationData)
    {
        Assert.Null(LauncherSettings.DefaultGameFolder(localApplicationData));
    }

    [Fact]
    public void DefaultGameFolder_IsUnderLocalApplicationData()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Valdren", "jogo");

        var folder = LauncherSettings.DefaultGameFolder();

        Assert.Equal(expected, folder);
        Assert.NotEqual(AppContext.BaseDirectory, folder);
        Assert.NotEqual(LauncherSettings.DefaultDataDirectory(), folder);
    }

    [Fact]
    public void DefaultGameFolder_OnWindows_IsUnderLocalAppData()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var localAppData = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        Assert.False(string.IsNullOrEmpty(localAppData));
        Assert.StartsWith(localAppData, LauncherSettings.DefaultGameFolder(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DefaultGameFolder_OnMacOS_IsUnderApplicationSupport()
    {
        if (!OperatingSystem.IsMacOS())
        {
            return;
        }

        var home = Environment.GetEnvironmentVariable("HOME");
        Assert.False(string.IsNullOrEmpty(home));
        Assert.StartsWith(
            Path.Combine(home!, "Library", "Application Support"),
            LauncherSettings.DefaultGameFolder(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ResolveGameFolder_WithoutGameFolder_ReturnsDefault()
    {
        Assert.Equal(LauncherSettings.DefaultGameFolder(), new LauncherSettings().ResolveGameFolder());
    }

    [Fact]
    public void ResolveGameFolder_WithGameFolder_ReturnsIt()
    {
        var folder = Path.Combine(_data.Path, "Jogos", "Valdren");

        Assert.Equal(folder, new LauncherSettings { GameFolder = folder }.ResolveGameFolder());
    }

    [Fact]
    public void ResolveGameFolder_WithBlankGameFolderInFile_ReturnsDefault()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, "{\"pastaDoJogo\": \"   \"}");

        var loaded = LauncherSettings.Load(SettingsPath);

        Assert.Equal(LauncherSettings.DefaultGameFolder(), loaded.ResolveGameFolder());
    }
}
