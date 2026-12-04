using Valdren.Shared.Combat;
using Valdren.Shared.Data;

namespace Valdren.Shared.Pvp;

/// <summary>
/// Regras puras do PvP (ver <c>docs/tecnico/pvp.md</c>): quem pode bater em
/// quem, a marcação, o karma e as penalidades da morte com karma. Sem
/// relógio nem rede; o sorteio vem por <see cref="ICombatRandom"/>.
/// </summary>
/// <remarks>
/// Os valores são PROVISÓRIOS e decididos por delegação, a revisar (ver
/// <c>docs/design/2026-12-04-valores-provisorios-pvp.md</c>).
/// </remarks>
public static class PvpRules
{
    /// <summary>Nível mínimo para bater e para apanhar de jogador. PROVISÓRIO.</summary>
    public const int MinLevel = 20;

    /// <summary>Duração da marcação, em segundos, renovada a cada golpe. PROVISÓRIO.</summary>
    public const int FlagDurationSeconds = 30;

    /// <summary>Karma ganho por matar um jogador <see cref="PvpStatus.Normal"/>. PROVISÓRIO.</summary>
    public const int KarmaPerKill = 100;

    /// <summary>Teto do karma. PROVISÓRIO.</summary>
    public const int MaxKarma = 10_000;

    /// <summary>Karma que cai por abate de monstro que dá experiência ao jogador. PROVISÓRIO.</summary>
    public const int KarmaPerMonsterKill = 5;

    /// <summary>Multiplicador da perda de experiência na morte com karma, em porcentagem. PROVISÓRIO.</summary>
    public const int KarmaDeathLossPercent = 200;

    /// <summary>Chance, em porcentagem, de derrubar um item na morte com karma. PROVISÓRIO.</summary>
    public const int DropChancePercent = 25;

    /// <summary>Duração da marcação.</summary>
    public static TimeSpan FlagDuration { get; } = TimeSpan.FromSeconds(FlagDurationSeconds);

    /// <summary>
    /// Status no instante dado: karma maior que 0 dá <see cref="PvpStatus.Karma"/>;
    /// senão, marcado e dentro do prazo (agora menor que o fim) dá
    /// <see cref="PvpStatus.Flagged"/>; senão, <see cref="PvpStatus.Normal"/>.
    /// </summary>
    /// <param name="karma">Karma atual.</param>
    /// <param name="flaggedUntil">Fim da marcação; <c>null</c> sem marcação.</param>
    /// <param name="now">Agora, no mesmo relógio.</param>
    public static PvpStatus StatusOf(int karma, TimeSpan? flaggedUntil, TimeSpan now)
    {
        if (karma > 0)
        {
            return PvpStatus.Karma;
        }

        return flaggedUntil is { } until && now < until ? PvpStatus.Flagged : PvpStatus.Normal;
    }

    /// <summary>Diz se o nível basta para o PvP (≥ <see cref="MinLevel"/>).</summary>
    public static bool MeetsLevel(int level) => level >= MinLevel;

    /// <summary>
    /// Diz se um jogador pode bater em outro (o ataque básico e as skills de
    /// alvo único <c>inimigo</c>): zona não segura, os dois vivos, os dois no
    /// nível mínimo, fora do mesmo grupo e o alvo marcado ou com karma, ou
    /// escolhido de propósito (forçado). Alcance, linha de visão e intervalo
    /// ficam com quem chama, como no ataque a monstro.
    /// </summary>
    /// <param name="isSafeZone">Se a zona é segura.</param>
    /// <param name="attackerLevel">Nível de quem bate.</param>
    /// <param name="targetLevel">Nível do alvo.</param>
    /// <param name="bothAlive">Se os dois estão vivos (e são jogadores diferentes, com perfil de combate).</param>
    /// <param name="sameParty">Se estão no mesmo grupo.</param>
    /// <param name="targetStatus">Status de PvP do alvo agora.</param>
    /// <param name="forced">Se quem bate escolheu o alvo pelo <c>ForceAttack</c> e não trocou de alvo depois.</param>
    public static bool CanAttack(
        bool isSafeZone,
        int attackerLevel,
        int targetLevel,
        bool bothAlive,
        bool sameParty,
        PvpStatus targetStatus,
        bool forced) =>
        !isSafeZone
        && bothAlive
        && MeetsLevel(attackerLevel)
        && MeetsLevel(targetLevel)
        && !sameParty
        && (targetStatus != PvpStatus.Normal || forced);

    /// <summary>Diz se o golpe marca quem bateu: bater em alvo com karma não marca; nos outros casos marca.</summary>
    /// <param name="targetStatus">Status do alvo no golpe.</param>
    public static bool FlagsAttacker(PvpStatus targetStatus) => targetStatus != PvpStatus.Karma;

    /// <summary>Diz se a morte dá karma ao matador: só vítima <see cref="PvpStatus.Normal"/>.</summary>
    /// <param name="victimStatusAtDeath">Status da vítima no instante da morte.</param>
    public static bool GivesKarma(PvpStatus victimStatusAtDeath) => victimStatusAtDeath == PvpStatus.Normal;

    /// <summary>Karma depois de matar um jogador <see cref="PvpStatus.Normal"/>: soma <see cref="KarmaPerKill"/>, até o teto.</summary>
    /// <param name="karma">Karma atual.</param>
    public static int AddKillKarma(int karma) =>
        (int)Math.Clamp((long)Math.Max(0, karma) + KarmaPerKill, 0, MaxKarma);

    /// <summary>Karma depois de um abate de monstro: cai <see cref="KarmaPerMonsterKill"/>, até 0.</summary>
    /// <param name="karma">Karma atual.</param>
    public static int ReduceByMonsterKill(int karma) => Math.Max(0, karma - KarmaPerMonsterKill);

    /// <summary>Multiplicador da perda de experiência na morte: <see cref="KarmaDeathLossPercent"/> com karma, 100 sem.</summary>
    /// <param name="karma">Karma no instante da morte.</param>
    public static int DeathLossMultiplierPercent(int karma) => karma > 0 ? KarmaDeathLossPercent : 100;

    /// <summary>
    /// Diz se o item pode cair na morte com karma: nunca item de missão
    /// (<see cref="ItemType.Quest"/>) nem moeda (<see cref="ItemType.Currency"/>,
    /// o <c>ouro</c>).
    /// </summary>
    /// <param name="item">Dados do item.</param>
    public static bool CanDropOnDeath(ItemData item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Type is not (ItemType.Quest or ItemType.Currency);
    }

    /// <summary>
    /// Sorteia se a morte derruba um item: só com karma maior que 0, com
    /// <see cref="DropChancePercent"/> de chance (sorteio de 0 a 99 menor que a chance).
    /// </summary>
    /// <param name="karma">Karma no instante da morte.</param>
    /// <param name="random">Sorteio.</param>
    public static bool ShouldDrop(int karma, ICombatRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return karma > 0 && random.Next(0, 100) < DropChancePercent;
    }

    /// <summary>Sorteia a posição do item que cai entre os candidatos.</summary>
    /// <param name="candidateCount">Quantidade de candidatos.</param>
    /// <param name="random">Sorteio.</param>
    /// <returns>Posição de 0 a <paramref name="candidateCount"/> − 1; −1 sem candidatos.</returns>
    public static int PickDrop(int candidateCount, ICombatRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return candidateCount <= 0 ? -1 : random.Next(0, candidateCount);
    }
}
