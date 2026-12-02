using System.Diagnostics.CodeAnalysis;
using Valdren.Shared.Data;

namespace Valdren.Server;

/// <summary>
/// Carga dos dados do jogo (<c>data/*.json</c>) ao subir o servidor. Fica fora
/// do <c>Program.cs</c> para ser testada sem subir o servidor.
/// </summary>
public static class GameDataSetup
{
    /// <summary>
    /// Carrega e valida os arquivos da pasta. Com erro, escreve todos eles em
    /// <paramref name="errorLog"/>, um por linha.
    /// </summary>
    /// <param name="dataDir">Pasta dos dados (<c>data/</c> ao lado do executável).</param>
    /// <param name="errorLog">Onde escrever os erros (o servidor usa <see cref="Console.Error"/>).</param>
    /// <param name="data">Os dados carregados; <c>null</c> com erro.</param>
    /// <param name="specs">Arquivos esperados; padrão <see cref="GameDataLoader.DefaultSpecs"/>.</param>
    /// <returns><c>false</c> se algum arquivo falta ou é inválido.</returns>
    public static bool TryLoad(
        string dataDir,
        TextWriter errorLog,
        [NotNullWhen(true)] out GameData? data,
        IReadOnlyList<DataFileSpec>? specs = null)
    {
        ArgumentNullException.ThrowIfNull(dataDir);
        ArgumentNullException.ThrowIfNull(errorLog);

        var result = GameDataLoader.LoadDirectory(dataDir, specs);
        if (result.Success)
        {
            data = result.Data;
            return true;
        }

        errorLog.WriteLine($"Os dados do jogo em '{dataDir}' têm {result.Errors.Count} erro(s):");
        foreach (var error in result.Errors)
        {
            errorLog.WriteLine($"  - {error}");
        }

        data = null;
        return false;
    }
}
