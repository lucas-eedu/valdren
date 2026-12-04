using Valdren.Shared.Combat;

namespace Valdren.Server.World.Bosses;

/// <summary>
/// O Arauto Cinzento (santuário da Orla): persegue o jogador vivo com mais
/// dano efetivo nele (empate, quem golpeou primeiro); quando o alvo morre,
/// passa ao próximo de mais dano; lança a Chuva de Cinzas no tile de um
/// jogador sorteado no alcance. PROVISÓRIO
/// (docs/design/2026-12-02-valores-provisorios-chefes.md).
/// </summary>
public sealed class HeraldBehavior : IBossBehavior
{
    /// <summary>Id do Arauto em <c>data/monsters.json</c>.</summary>
    public const string Id = "arauto-cinzento";

    /// <inheritdoc />
    public string MonsterId => Id;

    /// <inheritdoc />
    public bool UsesAreaSkill => true;

    /// <summary>
    /// O jogador elegível com mais dano na tabela (empate, o primeiro da
    /// tabela); sem ninguém elegível com dano, mantém o alvo atual.
    /// </summary>
    public int? ChooseTarget(
        IReadOnlyList<(int PlayerId, long Damage)> damage, Func<int, bool> isEligible, int? currentTargetId) =>
        TopDamage(damage, isEligible) ?? currentTargetId;

    /// <summary>O próximo de mais dano, vivo na zona; sem ninguém, <c>null</c> (volta ao ponto).</summary>
    public int? ChooseTargetAfterDeath(IReadOnlyList<(int PlayerId, long Damage)> damage, Func<int, bool> isEligible) =>
        TopDamage(damage, isEligible);

    /// <summary>Sorteia um dos tiles candidatos; sem candidato, não lança.</summary>
    public (int X, int Y)? ChooseAreaTile(IReadOnlyList<(int X, int Y)> candidates, ICombatRandom random)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(random);

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates[Math.Clamp(random.Next(0, candidates.Count), 0, candidates.Count - 1)];
    }

    private static int? TopDamage(IReadOnlyList<(int PlayerId, long Damage)> damage, Func<int, bool> isEligible)
    {
        ArgumentNullException.ThrowIfNull(damage);
        ArgumentNullException.ThrowIfNull(isEligible);

        int? best = null;
        var bestDamage = 0L;
        foreach (var (playerId, amount) in damage)
        {
            if (amount > bestDamage && isEligible(playerId))
            {
                best = playerId;
                bestDamage = amount;
            }
        }

        return best;
    }
}
