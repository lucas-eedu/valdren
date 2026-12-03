using Valdren.Shared.Combat;

namespace Valdren.Server.World.Bosses;

/// <summary>
/// Brask, o Meio-Nome (Vau do Tharn). Alvo e reação à morte do alvo seguem a
/// IA comum (persegue quem o provocou; alvo morto, volta ao ponto) e ele não
/// tem skill de área. O que o distingue vem dos dados: a fase de 50% (chama 2
/// Saqueadores e usa a Fúria do Meio-Nome nele mesmo) e a perseguição curta.
/// PROVISÓRIO (docs/design/2026-12-02-valores-provisorios-chefes.md).
/// </summary>
public sealed class BraskBehavior : IBossBehavior
{
    /// <summary>Id do Brask em <c>data/monsters.json</c>.</summary>
    public const string Id = "brask-o-meio-nome";

    /// <inheritdoc />
    public string MonsterId => Id;

    /// <inheritdoc />
    public bool UsesAreaSkill => false;

    /// <inheritdoc />
    public int? ChooseTarget(
        IReadOnlyList<(int PlayerId, long Damage)> damage, Func<int, bool> isEligible, int? currentTargetId) =>
        currentTargetId;

    /// <inheritdoc />
    public int? ChooseTargetAfterDeath(IReadOnlyList<(int PlayerId, long Damage)> damage, Func<int, bool> isEligible) =>
        null;

    /// <inheritdoc />
    public (int X, int Y)? ChooseAreaTile(IReadOnlyList<(int X, int Y)> candidates, ICombatRandom random) => null;
}
