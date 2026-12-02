using Valdren.Shared.Data;

namespace Valdren.Shared.Stats;

/// <summary>
/// Cálculo puro dos atributos de um personagem: classe, nível e
/// modificadores (os bônus do equipamento, de <c>Equipment.TotalBonuses</c>).
/// O resultado com o equipamento é a "base" sobre a qual a zona aplica os
/// efeitos de skill. Sem rede, banco nem relógio.
/// </summary>
/// <remarks>
/// Fórmula: <c>Level1 + PerLevel × (nível − 1) + soma dos modificadores</c>.
/// Atributos fixos por classe, sem distribuição de pontos (decisão da base).
/// Depois da soma, vida e mana máximas, intervalo e alcance do ataque têm piso
/// 1 e os demais piso 0, para bônus negativos não gerarem valores absurdos.
/// </remarks>
public static class StatCalculator
{
    /// <summary>Menor nível de personagem.</summary>
    public const int MinLevel = 1;

    /// <summary>Maior nível da base (escopo **decidido**: níveis 1–30).</summary>
    public const int MaxLevel = 30;

    /// <summary>Diz se o nível está entre <see cref="MinLevel"/> e <see cref="MaxLevel"/>.</summary>
    public static bool IsValidLevel(int level) => level is >= MinLevel and <= MaxLevel;

    /// <summary>Calcula os atributos da classe no nível, com os modificadores.</summary>
    /// <param name="cls">Classe, com os valores do nível 1 e o ganho por nível.</param>
    /// <param name="level">Nível, de <see cref="MinLevel"/> a <see cref="MaxLevel"/>.</param>
    /// <param name="modifiers">Bônus somados ao resultado; nulo ou vazio é nenhum.</param>
    /// <exception cref="ArgumentOutOfRangeException">Nível fora de 1..30.</exception>
    public static CharacterStats Compute(ClassData cls, int level, IReadOnlyList<CharacterStats>? modifiers = null)
    {
        ArgumentNullException.ThrowIfNull(cls);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, MinLevel);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, MaxLevel);

        return WithModifiers(cls.Level1 + cls.PerLevel.Times(level - 1), modifiers);
    }

    /// <summary>
    /// Soma os modificadores aos atributos base e aplica os pisos: vida e
    /// mana máximas, intervalo e alcance do ataque ≥ 1, os demais ≥ 0. É o
    /// mesmo passo final de <see cref="Compute"/>, usado também pela zona para
    /// os efeitos de skill (monstros não têm <see cref="ClassData"/>).
    /// </summary>
    /// <param name="baseStats">Atributos base (classe e nível, ou monstro no nível).</param>
    /// <param name="modifiers">Bônus somados; nulo ou vazio é nenhum.</param>
    public static CharacterStats WithModifiers(CharacterStats baseStats, IReadOnlyList<CharacterStats>? modifiers)
    {
        ArgumentNullException.ThrowIfNull(baseStats);

        var total = baseStats;
        if (modifiers is not null)
        {
            foreach (var modifier in modifiers)
            {
                ArgumentNullException.ThrowIfNull(modifier, nameof(modifiers));
                total += modifier;
            }
        }

        return new CharacterStats(
            Math.Max(1, total.MaxHp),
            Math.Max(1, total.MaxMp),
            Math.Max(0, total.PhysicalAttack),
            Math.Max(0, total.MagicAttack),
            Math.Max(0, total.PhysicalDefense),
            Math.Max(0, total.MagicDefense),
            Math.Max(1, total.AttackIntervalMs),
            Math.Max(1, total.AttackRangeTiles),
            Math.Max(0, total.HpRegenTenths),
            Math.Max(0, total.MpRegenTenths));
    }
}
