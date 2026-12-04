using Valdren.Shared.Data;

namespace Valdren.Shared.Economy;

/// <summary>
/// Regras puras da economia mínima (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>): o ouro é um item do
/// inventário (<see cref="GoldItemId"/>, tipo <c>moeda</c>) e os monstros
/// dão ouro a quem recebe o abate. Sem relógio, rede nem banco.
/// </summary>
public static class EconomyRules
{
    /// <summary>Id do item de ouro em <c>data/items.json</c>.</summary>
    public const string GoldItemId = "ouro";

    /// <summary>
    /// Ouro por nível do monstro abatido, dividido entre os elegíveis do
    /// abate. PROVISÓRIO: ver <c>docs/design/2026-12-04-valores-provisorios-lojas.md</c>.
    /// O servidor liga com este valor; o padrão do <c>ZoneOptions</c> é 0 (desligado).
    /// </summary>
    public const int GoldPerMonsterLevel = 3;

    /// <summary>
    /// Confere, na partida do servidor, que o item <see cref="GoldItemId"/>
    /// existe nos dados e é do tipo <c>moeda</c>.
    /// </summary>
    /// <returns><c>null</c> se está certo; senão, a mensagem do problema.</returns>
    public static string? GoldItemProblem(GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        if (!gameData.TryGetItem(GoldItemId, out var item))
        {
            return $"O item '{GoldItemId}' não existe em data/items.json; as lojas de jogador precisam dele.";
        }

        return item.Type == ItemType.Currency
            ? null
            : $"O item '{GoldItemId}' em data/items.json precisa ser do tipo moeda.";
    }

    /// <summary>
    /// Ouro de cada elegível do abate: <c>max(1, nível × porNível / elegíveis)</c>
    /// com <paramref name="perLevel"/> maior que 0; 0 com
    /// <paramref name="perLevel"/> 0 (ou menor) ou sem elegíveis.
    /// </summary>
    /// <param name="monsterLevel">Nível do monstro (menor que 1 conta como 1).</param>
    /// <param name="eligibleCount">Quantos dividem o abate.</param>
    /// <param name="perLevel">Ouro por nível do monstro.</param>
    public static int GoldShare(int monsterLevel, int eligibleCount, int perLevel)
    {
        if (perLevel <= 0 || eligibleCount < 1)
        {
            return 0;
        }

        var total = (long)Math.Max(1, monsterLevel) * perLevel;
        var share = total / eligibleCount;
        return (int)Math.Clamp(share, 1, int.MaxValue);
    }
}
