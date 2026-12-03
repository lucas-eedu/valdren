using Valdren.Shared.Combat;

namespace Valdren.Server.World.Bosses;

/// <summary>
/// Decisões puras de um chefe, sem rede e sem a zona: quem perseguir, onde
/// lançar a skill de área e o que fazer quando o alvo morre. A zona chama
/// estas decisões na fase dos chefes do passo (ver <c>docs/tecnico/chefes.md</c>).
/// </summary>
public interface IBossBehavior
{
    /// <summary>Id do monstro em <c>data/monsters.json</c> a que o comportamento se liga.</summary>
    string MonsterId { get; }

    /// <summary>Se o chefe lança a primeira skill <c>area_no_chao</c> da lista dele quando a recarga vence.</summary>
    bool UsesAreaSkill { get; }

    /// <summary>
    /// Alvo do chefe em perseguição, a cada passo.
    /// </summary>
    /// <param name="damage">Tabela de dano do chefe (id do jogador, dano efetivo), na ordem do primeiro golpe.</param>
    /// <param name="isEligible">Se o jogador com o id está vivo na zona.</param>
    /// <param name="currentTargetId">Alvo atual.</param>
    /// <returns>O alvo escolhido (pode ser o atual).</returns>
    int? ChooseTarget(IReadOnlyList<(int PlayerId, long Damage)> damage, Func<int, bool> isEligible, int? currentTargetId);

    /// <summary>
    /// Novo alvo quando o alvo atual morre.
    /// </summary>
    /// <param name="damage">Tabela de dano do chefe, na ordem do primeiro golpe.</param>
    /// <param name="isEligible">Se o jogador com o id está vivo na zona (o morto já não está).</param>
    /// <returns>O novo alvo; <c>null</c> faz o chefe voltar ao ponto, como os outros monstros.</returns>
    int? ChooseTargetAfterDeath(IReadOnlyList<(int PlayerId, long Damage)> damage, Func<int, bool> isEligible);

    /// <summary>
    /// Tile central da skill de área.
    /// </summary>
    /// <param name="candidates">Tiles dos jogadores vivos no alcance e à vista, na ordem das entidades.</param>
    /// <param name="random">Sorteio de comportamento da zona.</param>
    /// <returns>O tile escolhido; <c>null</c> não lança.</returns>
    (int X, int Y)? ChooseAreaTile(IReadOnlyList<(int X, int Y)> candidates, ICombatRandom random);
}
