using Valdren.Launcher.Core.Update;

namespace Valdren.Tests.Launcher;

public sealed class UpdatePlannerTests : IDisposable
{
    private readonly TempDirectory _game = new();
    private readonly TempDirectory _release = new();

    public void Dispose()
    {
        _game.Dispose();
        _release.Dispose();
    }

    private static void Write(string folder, string relative, string contents)
    {
        var path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
    }

    private ClientManifest Release() => ManifestBuilder.Build(_release.Path, "1.0.0", 21);

    private void InstallRelease()
    {
        foreach (var file in Directory.EnumerateFiles(_release.Path, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(_release.Path, file);
            var target = Path.Combine(_game.Path, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: true);
        }
    }

    [Fact]
    public void NothingChanged_EmptyPlan()
    {
        Write(_release.Path, "Valdren.exe", "exe");
        Write(_release.Path, "data/a.pck", "pacote");
        InstallRelease();

        var plan = UpdatePlanner.Plan(Release(), Release(), _game.Path);

        Assert.True(plan.IsEmpty);
    }

    [Fact]
    public void ChangedFile_SameSize_IsDownloaded()
    {
        Write(_release.Path, "Valdren.exe", "exe");
        Write(_release.Path, "data/a.pck", "aaaa");
        InstallRelease();
        Write(_release.Path, "data/a.pck", "bbbb");

        var plan = UpdatePlanner.Plan(Release(), null, _game.Path);

        Assert.Equal(["data/a.pck"], plan.ToDownload.Select(file => file.Path));
        Assert.Empty(plan.ToDelete);
        Assert.Equal(4, plan.DownloadBytes);
    }

    [Fact]
    public void ChangedSize_IsDownloaded()
    {
        Write(_release.Path, "Valdren.exe", "exe");
        InstallRelease();
        Write(_release.Path, "Valdren.exe", "exe novo");

        var plan = UpdatePlanner.Plan(Release(), null, _game.Path);

        Assert.Equal(["Valdren.exe"], plan.ToDownload.Select(file => file.Path));
    }

    [Fact]
    public void NewFile_IsDownloaded()
    {
        Write(_release.Path, "Valdren.exe", "exe");
        InstallRelease();
        Write(_release.Path, "data/novo.pck", "novo");

        var plan = UpdatePlanner.Plan(Release(), null, _game.Path);

        Assert.Equal(["data/novo.pck"], plan.ToDownload.Select(file => file.Path));
    }

    [Fact]
    public void FileRemovedFromManifest_IsDeleted_WhenInstalledByLauncher()
    {
        Write(_release.Path, "Valdren.exe", "exe");
        Write(_release.Path, "antigo.pck", "velho");
        InstallRelease();
        var previous = Release();
        File.Delete(Path.Combine(_release.Path, "antigo.pck"));

        var plan = UpdatePlanner.Plan(Release(), previous, _game.Path);

        Assert.Empty(plan.ToDownload);
        Assert.Equal(["antigo.pck"], plan.ToDelete);
    }

    [Fact]
    public void PlayerFile_IsNeverDeleted()
    {
        Write(_release.Path, "Valdren.exe", "exe");
        InstallRelease();
        var previous = Release();
        Write(_game.Path, "capturas/foto.png", "minha foto");

        var withLocal = UpdatePlanner.Plan(Release(), previous, _game.Path);
        var withoutLocal = UpdatePlanner.Plan(Release(), null, _game.Path);

        Assert.True(withLocal.IsEmpty);
        Assert.True(withoutLocal.IsEmpty);
    }

    [Fact]
    public void RemovedFileAlreadyGone_IsNotListed()
    {
        Write(_release.Path, "Valdren.exe", "exe");
        Write(_release.Path, "antigo.pck", "velho");
        var previous = Release();
        File.Delete(Path.Combine(_release.Path, "antigo.pck"));
        InstallRelease();

        var plan = UpdatePlanner.Plan(Release(), previous, _game.Path);

        Assert.Empty(plan.ToDelete);
    }
}
