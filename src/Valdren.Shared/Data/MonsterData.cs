namespace Valdren.Shared.Data;

/// <summary>
/// Monstro, lido de <c>data/monsters.json</c>. Faixas de nível e comportamento
/// da tabela de monstros em <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>;
/// ainda sem números de combate.
/// </summary>
/// <param name="Id">Id fixo (por exemplo <c>coelho-de-chifre</c>).</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="MinLevel">Menor nível em que aparece (pelo menos 1).</param>
/// <param name="MaxLevel">Maior nível em que aparece (pelo menos <paramref name="MinLevel"/>).</param>
/// <param name="Behavior">Comportamento diante do jogador.</param>
public sealed record MonsterData(string Id, string Name, int MinLevel, int MaxLevel, MonsterBehavior Behavior);
