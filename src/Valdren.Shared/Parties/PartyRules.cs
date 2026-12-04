namespace Valdren.Shared.Parties;

/// <summary>
/// Regras puras do grupo (ver <c>docs/tecnico/grupo.md</c>): tamanho,
/// expiração do convite, distância e divisão da experiência de abate e as
/// frações do estado do grupo. Sem relógio, rede nem banco.
/// </summary>
public static class PartyRules
{
    /// <summary>
    /// Máximo de membros num grupo. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-02-valores-provisorios-grupo.md</c>.
    /// </summary>
    public const int MaxMembers = 5;

    /// <summary>Distância máxima (Chebyshev, em tiles) do monstro para dividir o abate. PROVISÓRIO.</summary>
    public const int ShareRangeTiles = 30;

    /// <summary>Bônus, em pontos percentuais da experiência base, por membro elegível além do primeiro. PROVISÓRIO.</summary>
    public const int BonusPercentPerExtraMember = 10;

    /// <summary>Tempo até um convite sem resposta expirar. PROVISÓRIO.</summary>
    public static readonly TimeSpan InviteTimeout = TimeSpan.FromSeconds(30);

    /// <summary>Intervalo do envio periódico do estado do grupo. PROVISÓRIO.</summary>
    public static readonly TimeSpan StateInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Parte da experiência base do monstro de cada membro elegível, antes da
    /// redução por nível de cada um: total = ⌊base × (100 + 10 × (n − 1) + bônus da zona) / 100⌋,
    /// parte = ⌊total / n⌋, mínimo 1 com base maior que 0. Com 1 elegível,
    /// devolve a base sem mudança (o jogo solo fica igual, com ou sem bônus da zona).
    /// </summary>
    /// <param name="baseExperience">Experiência do monstro no nível dele; em grupo, 0 ou negativa dá 0.</param>
    /// <param name="eligibleCount">Membros elegíveis (quem recebe o abate incluído).</param>
    /// <param name="zoneBonusPercent">
    /// Bônus de grupo da zona, em pontos percentuais (<c>bonus_grupo_xp</c>);
    /// 0 é a divisão sem bônus de zona.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="eligibleCount"/> menor que 1 ou <paramref name="zoneBonusPercent"/> negativo.
    /// </exception>
    public static long ShareBaseExperience(long baseExperience, int eligibleCount, int zoneBonusPercent = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(eligibleCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(zoneBonusPercent);

        if (eligibleCount == 1)
        {
            return baseExperience;
        }

        if (baseExperience <= 0)
        {
            return 0;
        }

        var percent = 100L + (BonusPercentPerExtraMember * (eligibleCount - 1L)) + zoneBonusPercent;
        var total = baseExperience * percent / 100;
        return Math.Max(1, total / eligibleCount);
    }

    /// <summary>
    /// Chance de um item de <c>drops</c> do monstro com o bônus de grupo da
    /// zona: com 2 ou mais elegíveis, min(100, ⌊chance × (100 + bônus) / 100⌋);
    /// com 1 elegível, a chance sem mudança.
    /// </summary>
    /// <param name="chancePercent">Chance do item nos dados, em porcentagem.</param>
    /// <param name="eligibleCount">Membros elegíveis do abate.</param>
    /// <param name="lootBonusPercent">Bônus de loot da zona (<c>bonus_grupo_loot</c>); 0 é sem bônus.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="eligibleCount"/> menor que 1 ou <paramref name="lootBonusPercent"/> negativo.
    /// </exception>
    public static int BonusedDropChance(int chancePercent, int eligibleCount, int lootBonusPercent)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(eligibleCount, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(lootBonusPercent);

        if (eligibleCount == 1 || chancePercent <= 0)
        {
            return chancePercent;
        }

        var bonused = (long)chancePercent * (100 + lootBonusPercent) / 100;
        return (int)Math.Min(100, bonused);
    }

    /// <summary>
    /// <paramref name="current"/> sobre <paramref name="max"/> em milésimos,
    /// preso a 0..1000 e arredondado para cima enquanto houver valor (só o 0
    /// dá 0, como a vida do <c>EntityDamaged</c>); máximo 0 ou negativo dá 0.
    /// </summary>
    public static int Permille(long current, long max)
    {
        if (max <= 0 || current <= 0)
        {
            return 0;
        }

        if (current >= max)
        {
            return 1000;
        }

        return (int)Math.Clamp(((current * 1000) + max - 1) / max, 1, 1000);
    }
}
