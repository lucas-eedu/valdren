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
}
