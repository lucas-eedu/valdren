using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Os dados reais de <c>data/</c>, copiados para a saída dos testes e
/// carregados uma vez pelo <see cref="GameDataLoader"/>.
/// </summary>
public static class TestGameData
{
    private static readonly Lazy<GameData> Loaded = new(() =>
    {
        var result = GameDataLoader.LoadDirectory(DataDir);
        return result.Data
            ?? throw new InvalidOperationException(
                "Dados de data/ inválidos: " + string.Join(Environment.NewLine, result.Errors));
    });

    /// <summary>Pasta <c>data/</c> na saída dos testes.</summary>
    public static string DataDir => Path.Combine(AppContext.BaseDirectory, "data");

    /// <summary>Os dados reais do jogo.</summary>
    public static GameData Real => Loaded.Value;
}
