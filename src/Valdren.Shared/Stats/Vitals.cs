namespace Valdren.Shared.Stats;

/// <summary>
/// Vida e mana atuais de um personagem em jogo, com as máximas e os
/// acumuladores da regeneração. Classe pura e mutável: sem relógio, rede nem
/// banco; quem chama decide quando há um pulso.
/// </summary>
/// <remarks>
/// A regeneração é só com inteiros. A cada pulso (um por segundo), o
/// acumulador recebe, em unidades de 1/<see cref="UnitsPerPoint"/> de ponto,
/// <c>regenTenths × </c><see cref="OutOfCombatFactor"/> fora de combate e
/// <c>regenTenths × </c><see cref="InCombatFactor"/> em combate; a cada
/// <see cref="UnitsPerPoint"/> unidades, +1 ponto. Como um décimo vale 4
/// unidades, fora de combate o ganho é <c>regenTenths / 10</c> por pulso e em
/// combate um quarto disso. Ao chegar no máximo, o valor fica no máximo e o
/// acumulador zera. Vida ou mana em 0 continuam em 0 até a regeneração subir
/// (a morte é de outra tarefa).
/// </remarks>
public sealed class Vitals
{
    /// <summary>Unidades do acumulador que valem um ponto de vida ou mana.</summary>
    public const int UnitsPerPoint = 40;

    /// <summary>Unidades por décimo de regeneração, por pulso, fora de combate.</summary>
    public const int OutOfCombatFactor = 4;

    /// <summary>
    /// Unidades por décimo de regeneração, por pulso, em combate: um quarto
    /// de <see cref="OutOfCombatFactor"/>. PROVISÓRIO: "um quarto em combate"
    /// fixado na issue (ver <c>docs/design/2026-12-02-valores-provisorios-atributos.md</c>).
    /// </summary>
    public const int InCombatFactor = 1;

    /// <summary>Cria com as máximas e os valores salvos.</summary>
    /// <param name="maxHp">Vida máxima (pelo menos 1).</param>
    /// <param name="maxMp">Mana máxima (pelo menos 1).</param>
    /// <param name="currentHp">Vida salva; nulo é cheia, acima do máximo é cortada, negativa vira 0.</param>
    /// <param name="currentMp">Mana salva; mesmas regras da vida.</param>
    public Vitals(int maxHp, int maxMp, int? currentHp = null, int? currentMp = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxHp, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMp, 1);

        MaxHp = maxHp;
        MaxMp = maxMp;
        CurrentHp = Clamp(currentHp ?? maxHp, maxHp);
        CurrentMp = Clamp(currentMp ?? maxMp, maxMp);
    }

    /// <summary>Vida atual, de 0 a <see cref="MaxHp"/>.</summary>
    public int CurrentHp { get; private set; }

    /// <summary>Vida máxima.</summary>
    public int MaxHp { get; private set; }

    /// <summary>Mana atual, de 0 a <see cref="MaxMp"/>.</summary>
    public int CurrentMp { get; private set; }

    /// <summary>Mana máxima.</summary>
    public int MaxMp { get; private set; }

    /// <summary>Unidades acumuladas da regeneração de vida, de 0 a <see cref="UnitsPerPoint"/> − 1.</summary>
    public int HpRegenUnits { get; private set; }

    /// <summary>Unidades acumuladas da regeneração de mana, de 0 a <see cref="UnitsPerPoint"/> − 1.</summary>
    public int MpRegenUnits { get; private set; }

    /// <summary>Cria com as máximas dos atributos e os valores salvos (ver o construtor).</summary>
    public static Vitals FromStats(CharacterStats stats, int? currentHp = null, int? currentMp = null)
    {
        ArgumentNullException.ThrowIfNull(stats);
        return new Vitals(stats.MaxHp, stats.MaxMp, currentHp, currentMp);
    }

    /// <summary>
    /// Troca as máximas (mudança de nível, equipamento ou efeito) e corta os
    /// valores atuais que passarem delas.
    /// </summary>
    /// <returns>Se algum valor mudou.</returns>
    public bool SetMax(int maxHp, int maxMp)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxHp, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMp, 1);

        var before = (MaxHp, MaxMp, CurrentHp, CurrentMp);
        MaxHp = maxHp;
        MaxMp = maxMp;
        CurrentHp = Clamp(CurrentHp, maxHp);
        CurrentMp = Clamp(CurrentMp, maxMp);
        return before != (MaxHp, MaxMp, CurrentHp, CurrentMp);
    }

    /// <summary>Se a vida atual é 0.</summary>
    public bool IsDead => CurrentHp == 0;

    /// <summary>Tira vida, nunca abaixo de 0. Quantia ≤ 0 não muda nada.</summary>
    /// <param name="amount">Dano recebido.</param>
    /// <returns>Se a vida mudou.</returns>
    public bool TakeDamage(int amount)
    {
        if (amount <= 0 || CurrentHp == 0)
        {
            return false;
        }

        CurrentHp = Math.Max(0, CurrentHp - amount);
        return true;
    }

    /// <summary>Gasta mana, só se houver o suficiente. Quantia ≤ 0 sempre dá certo sem mudar nada.</summary>
    /// <param name="amount">Mana a gastar.</param>
    /// <returns>Se a mana foi gasta (falso, sem mudar nada, quando falta mana).</returns>
    public bool TrySpendMp(int amount)
    {
        if (amount <= 0)
        {
            return true;
        }

        if (CurrentMp < amount)
        {
            return false;
        }

        CurrentMp -= amount;
        return true;
    }

    /// <summary>
    /// Devolve vida até a máxima. Morto (vida 0) não é curado; quantia ≤ 0
    /// não muda nada.
    /// </summary>
    /// <param name="amount">Cura pedida.</param>
    /// <returns>Quanto a vida subiu de fato (0 a <paramref name="amount"/>).</returns>
    public int Heal(int amount)
    {
        if (amount <= 0 || CurrentHp == 0)
        {
            return 0;
        }

        var before = CurrentHp;
        CurrentHp = (int)Math.Min(MaxHp, (long)CurrentHp + amount);
        return CurrentHp - before;
    }

    /// <summary>
    /// Devolve mana até a máxima. Morto (vida 0) não recebe; quantia ≤ 0 não
    /// muda nada.
    /// </summary>
    /// <param name="amount">Mana pedida.</param>
    /// <returns>Quanto a mana subiu de fato (0 a <paramref name="amount"/>).</returns>
    public int RestoreMp(int amount)
    {
        if (amount <= 0 || CurrentHp == 0)
        {
            return 0;
        }

        var before = CurrentMp;
        CurrentMp = (int)Math.Min(MaxMp, (long)CurrentMp + amount);
        return CurrentMp - before;
    }

    /// <summary>
    /// Enche a vida e a mana até as máximas e zera os acumuladores da
    /// regeneração (monstro que volta ao ponto ou reaparece).
    /// </summary>
    /// <returns>Se a vida ou a mana atual mudou.</returns>
    public bool RestoreFull()
    {
        var changed = CurrentHp != MaxHp || CurrentMp != MaxMp;
        CurrentHp = MaxHp;
        CurrentMp = MaxMp;
        HpRegenUnits = 0;
        MpRegenUnits = 0;
        return changed;
    }

    /// <summary>Um pulso de regeneração de vida e mana.</summary>
    /// <param name="stats">Atributos atuais (só a regeneração é lida).</param>
    /// <param name="inCombat">Se o personagem está em combate (um quarto da regeneração).</param>
    /// <returns>Se a vida ou a mana atual mudou.</returns>
    public bool ApplyRegenPulse(CharacterStats stats, bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(stats);

        var factor = inCombat ? InCombatFactor : OutOfCombatFactor;
        var (hp, hpUnits, hpChanged) = Regen(CurrentHp, MaxHp, HpRegenUnits, stats.HpRegenTenths * factor);
        var (mp, mpUnits, mpChanged) = Regen(CurrentMp, MaxMp, MpRegenUnits, stats.MpRegenTenths * factor);
        CurrentHp = hp;
        HpRegenUnits = hpUnits;
        CurrentMp = mp;
        MpRegenUnits = mpUnits;
        return hpChanged || mpChanged;
    }

    private static (int Value, int Units, bool Changed) Regen(int current, int max, int units, int gain)
    {
        if (current >= max)
        {
            return (max, 0, false);
        }

        units += Math.Max(0, gain);
        var points = units / UnitsPerPoint;
        units %= UnitsPerPoint;
        var value = current + points;
        if (value >= max)
        {
            return (max, 0, points > 0);
        }

        return (value, units, points > 0);
    }

    private static int Clamp(int value, int max) => Math.Clamp(value, 0, max);
}
