using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Valores de sistema da IA dos monstros, iguais para todos os monstros.
/// Ficam no código porque são regra de sistema, não número de conteúdo (os
/// números de cada monstro ficam em <c>data/monsters.json</c>).
/// </summary>
/// <remarks>
/// PROVISÓRIOS (ver <c>docs/design/2026-12-02-valores-provisorios-monstros.md</c>):
/// pausa entre passos de vagar sorteada em [2000, 5000] ms; raio de vagar =
/// <c>raio</c> do ponto + 3 tiles; A* limitado a 1024 tiles expandidos, numa
/// caixa de <c>chaseRadiusTiles</c> + 2 tiles em volta do ponto.
/// </remarks>
public sealed record MonsterAiOptions
{
    /// <summary>Menor pausa entre dois passos de vagar, em milissegundos. PROVISÓRIO; padrão 2000.</summary>
    public int WanderPauseMinMs { get; init; } = 2000;

    /// <summary>Maior pausa entre dois passos de vagar, em milissegundos. PROVISÓRIO; padrão 5000.</summary>
    public int WanderPauseMaxMs { get; init; } = 5000;

    /// <summary>
    /// Tiles a mais que o <c>raio</c> do ponto até onde o monstro vaga.
    /// PROVISÓRIO; padrão 3.
    /// </summary>
    public int WanderExtraRadiusTiles { get; init; } = 3;

    /// <summary>
    /// Limite de tiles expandidos por busca de caminho. PROVISÓRIO; padrão
    /// <see cref="TilePathfinder.DefaultMaxExpandedNodes"/> (1024).
    /// </summary>
    public int PathMaxExpandedNodes { get; init; } = TilePathfinder.DefaultMaxExpandedNodes;

    /// <summary>
    /// Tiles a mais que o <c>chaseRadiusTiles</c> do monstro na caixa da busca
    /// de caminho, em volta do ponto. PROVISÓRIO; padrão 2.
    /// </summary>
    public int PathBoxMarginTiles { get; init; } = 2;

    /// <summary>Confere os valores.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Pausa negativa, pausa máxima menor que a mínima, raio extra ou margem
    /// negativos, ou limite de tiles expandidos menor que 1.
    /// </exception>
    public void Validate()
    {
        ArgumentOutOfRangeException.ThrowIfNegative(WanderPauseMinMs, nameof(WanderPauseMinMs));
        ArgumentOutOfRangeException.ThrowIfLessThan(WanderPauseMaxMs, WanderPauseMinMs, nameof(WanderPauseMaxMs));
        ArgumentOutOfRangeException.ThrowIfNegative(WanderExtraRadiusTiles, nameof(WanderExtraRadiusTiles));
        ArgumentOutOfRangeException.ThrowIfLessThan(PathMaxExpandedNodes, 1, nameof(PathMaxExpandedNodes));
        ArgumentOutOfRangeException.ThrowIfNegative(PathBoxMarginTiles, nameof(PathBoxMarginTiles));
    }
}
