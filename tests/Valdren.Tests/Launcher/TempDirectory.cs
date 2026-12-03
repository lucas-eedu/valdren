namespace Valdren.Tests.Launcher;

/// <summary>Pasta temporária própria de um teste, apagada no fim.</summary>
internal sealed class TempDirectory : IDisposable
{
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "valdren-testes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // Pasta temporária: sobra para a limpeza do sistema.
        }
    }
}
