namespace Valdren.Shared.Combat;

/// <summary>
/// Escolhe o projétil desenhado num dano (#229). Guarda a última skill usada
/// por cada lançador e, quando chega um dano do mesmo atacante dentro de
/// <see cref="SkillWindowMs"/>, usa o tipo da skill; senão, o do ataque
/// básico. PROVISÓRIO (ver
/// <c>docs/design/2026-12-04-valores-provisorios-combate-a-distancia.md</c>):
/// todo dano de jogador em outro alvo tem projétil, mesmo encostado; dano de
/// monstro só a <see cref="MonsterMinDistanceTiles"/> tiles ou mais.
/// </summary>
public sealed class ProjectileSelector
{
    /// <summary>Janela, em milissegundos, para associar um dano ao <c>SkillUsed</c> do mesmo lançador (PROVISÓRIO).</summary>
    public const long SkillWindowMs = 250;

    /// <summary>Distância mínima, em tiles, para um dano de monstro ter projétil (PROVISÓRIO).</summary>
    public const int MonsterMinDistanceTiles = 2;

    private readonly Dictionary<int, (ProjectileKind Kind, long AtMs)> _lastSkill = [];

    /// <summary>Anota a skill que um lançador acabou de usar.</summary>
    /// <param name="casterId">Entidade que usou a skill.</param>
    /// <param name="kind">Tipo do projétil da skill (ver <see cref="ProjectileRules.ForSkill"/>).</param>
    /// <param name="nowMs">Instante do uso, em milissegundos.</param>
    public void NoteSkill(int casterId, ProjectileKind kind, long nowMs) => _lastSkill[casterId] = (kind, nowMs);

    /// <summary>
    /// O projétil de um dano, ou <c>null</c> quando não há projétil (atacante
    /// igual ao alvo, ou monstro a menos de <see cref="MonsterMinDistanceTiles"/>).
    /// </summary>
    /// <param name="attackerId">Quem deu o dano.</param>
    /// <param name="targetId">Quem levou o dano.</param>
    /// <param name="attackerIsPlayer">Se o atacante é jogador.</param>
    /// <param name="basicKind">Tipo do ataque básico do atacante (pela arma).</param>
    /// <param name="distanceTiles">Distância entre os dois, em tiles.</param>
    /// <param name="nowMs">Instante do dano, em milissegundos.</param>
    public ProjectileKind? ForDamage(
        int attackerId, int targetId, bool attackerIsPlayer, ProjectileKind basicKind, int distanceTiles, long nowMs)
    {
        if (attackerId == targetId)
        {
            return null;
        }

        if (!attackerIsPlayer && distanceTiles < MonsterMinDistanceTiles)
        {
            return null;
        }

        if (_lastSkill.TryGetValue(attackerId, out var noted))
        {
            var elapsed = nowMs - noted.AtMs;
            if (elapsed >= 0 && elapsed <= SkillWindowMs)
            {
                return noted.Kind;
            }

            _lastSkill.Remove(attackerId);
        }

        return basicKind;
    }

    /// <summary>Esquece a skill anotada de uma entidade (quando ela sai de vista).</summary>
    /// <param name="entityId">A entidade.</param>
    public void Forget(int entityId) => _lastSkill.Remove(entityId);

    /// <summary>Esquece todas as skills anotadas (troca de zona).</summary>
    public void Clear() => _lastSkill.Clear();
}
