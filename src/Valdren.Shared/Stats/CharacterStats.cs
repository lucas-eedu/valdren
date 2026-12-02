namespace Valdren.Shared.Stats;

/// <summary>
/// Atributos de combate de um personagem, todos inteiros. Serve para três
/// coisas: os valores do nível 1 de uma classe, o ganho por nível e o
/// resultado do <see cref="StatCalculator"/>; e também para os bônus de
/// equipamento e efeitos que entram nas próximas tarefas (somados com
/// o operador <c>+</c>).
/// </summary>
/// <param name="MaxHp">Vida máxima.</param>
/// <param name="MaxMp">Mana máxima.</param>
/// <param name="PhysicalAttack">Ataque físico.</param>
/// <param name="MagicAttack">Ataque mágico.</param>
/// <param name="PhysicalDefense">Defesa física.</param>
/// <param name="MagicDefense">Defesa mágica.</param>
/// <param name="AttackIntervalMs">Intervalo do ataque básico, em milissegundos.</param>
/// <param name="AttackRangeTiles">Alcance do ataque básico, em tiles.</param>
/// <param name="HpRegenTenths">Regeneração de vida, em décimos de ponto por segundo.</param>
/// <param name="MpRegenTenths">Regeneração de mana, em décimos de ponto por segundo.</param>
public sealed record CharacterStats(
    int MaxHp,
    int MaxMp,
    int PhysicalAttack,
    int MagicAttack,
    int PhysicalDefense,
    int MagicDefense,
    int AttackIntervalMs,
    int AttackRangeTiles,
    int HpRegenTenths,
    int MpRegenTenths)
{
    /// <summary>Todos os atributos em zero (o elemento neutro da soma).</summary>
    public static CharacterStats Zero { get; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    /// <summary>Soma atributo por atributo.</summary>
    public static CharacterStats operator +(CharacterStats left, CharacterStats right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return new CharacterStats(
            left.MaxHp + right.MaxHp,
            left.MaxMp + right.MaxMp,
            left.PhysicalAttack + right.PhysicalAttack,
            left.MagicAttack + right.MagicAttack,
            left.PhysicalDefense + right.PhysicalDefense,
            left.MagicDefense + right.MagicDefense,
            left.AttackIntervalMs + right.AttackIntervalMs,
            left.AttackRangeTiles + right.AttackRangeTiles,
            left.HpRegenTenths + right.HpRegenTenths,
            left.MpRegenTenths + right.MpRegenTenths);
    }

    /// <summary>Soma atributo por atributo (mesmo que o operador <c>+</c>).</summary>
    public static CharacterStats Add(CharacterStats left, CharacterStats right) => left + right;

    /// <summary>Cada atributo multiplicado pelo fator.</summary>
    public CharacterStats Times(int factor) => new(
        MaxHp * factor,
        MaxMp * factor,
        PhysicalAttack * factor,
        MagicAttack * factor,
        PhysicalDefense * factor,
        MagicDefense * factor,
        AttackIntervalMs * factor,
        AttackRangeTiles * factor,
        HpRegenTenths * factor,
        MpRegenTenths * factor);
}
