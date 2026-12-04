using Valdren.Shared.Messages;
using Valdren.Shared.Pvp;

namespace Valdren.Server.World;

/// <summary>
/// PvP na zona (ver <c>docs/tecnico/pvp.md</c>): o ataque forçado, quem pode
/// bater em quem, a marcação, o karma na morte por jogador, o envio do
/// <see cref="EntityPvpStatus"/> e o item no chão sem dono da morte com karma.
/// </summary>
public sealed partial class Zone
{
    private readonly List<long> _karmaChangedSessions = [];

    /// <summary>
    /// Sessões cujo karma subiu no último <see cref="Step"/> (matador de
    /// jogador sem marcação e sem karma), sem repetição, na ordem das mortes;
    /// a lista é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> KarmaChangedSessions => _karmaChangedSessions;

    /// <summary>Status de PvP do jogador da sessão agora; <c>null</c> se a sessão não está na zona.</summary>
    public PvpStatus? PvpStatusOf(long sessionId) =>
        _bySession.TryGetValue(sessionId, out var entity) ? entity.Pvp.StatusAt(_clock.Elapsed) : null;

    /// <summary>
    /// Ataque forçado (o item "Atacar" do menu): escolhe o jogador como alvo,
    /// pelas mesmas regras do <see cref="SetTarget"/>, e o marca como forçado,
    /// para o ataque valer mesmo sem marcação nem karma no alvo. Só vale para
    /// outro jogador visível; o resto é ignorado sem resposta. Se o ataque
    /// acontece fica com as regras de PvP, conferidas a cada golpe.
    /// </summary>
    /// <param name="sessionId">Sessão de quem pede.</param>
    /// <param name="entityId">Id da entidade do jogador.</param>
    public void ForceAttack(long sessionId, int entityId)
    {
        if (!_bySession.TryGetValue(sessionId, out var entity)
            || IsDeadPlayer(entity)
            || entity.Id == entityId
            || !_byId.TryGetValue(entityId, out var target)
            || !target.HasSession
            || target.Kind != EntityKind.Player
            || !Sees(entity, target.X, target.Y))
        {
            return;
        }

        entity.TargetId = entityId;
        entity.ForcedTargetId = entityId;
    }

    /// <summary>
    /// Recalcula o status de PvP do jogador da sessão e, se mudou, envia o
    /// <see cref="EntityPvpStatus"/> a quem o vê (usado depois da queda do karma).
    /// </summary>
    /// <returns><c>false</c> se a sessão não está na zona.</returns>
    public bool RefreshPvpStatus(long sessionId)
    {
        if (!_bySession.TryGetValue(sessionId, out var entity))
        {
            return false;
        }

        UpdatePvpStatus(entity, _clock.Elapsed);
        return true;
    }

    /// <summary>
    /// Põe o item no chão, no tile do jogador da sessão, sem dono: qualquer
    /// jogador pega, e ele some em <see cref="GroundLootLifetimeSeconds"/>
    /// (a queda da morte com karma).
    /// </summary>
    /// <returns><c>false</c> se a sessão não está na zona ou a quantidade não é positiva.</returns>
    public bool DropFreeLoot(long sessionId, string itemId, int quantity)
    {
        ArgumentNullException.ThrowIfNull(itemId);

        if (quantity <= 0 || !_bySession.TryGetValue(sessionId, out var player))
        {
            return false;
        }

        DropLoot(null, itemId, quantity, player.X, player.Y);
        return true;
    }

    /// <summary>
    /// Diz se o jogador pode bater no alvo jogador agora, pela
    /// <see cref="PvpRules.CanAttack"/>: zona, níveis, os dois vivos e com
    /// perfil, grupo, status do alvo e alvo forçado. Alcance, linha de visão e
    /// intervalo ficam com quem chama.
    /// </summary>
    private bool CanHitPlayer(Entity attacker, Entity target, TimeSpan now)
    {
        if (!attacker.HasSession
            || !target.HasSession
            || target.Kind != EntityKind.Player
            || ReferenceEquals(attacker, target))
        {
            return false;
        }

        var bothAlive = attacker.Stats is not null
            && target.Stats is not null
            && attacker.Vitals is { IsDead: false }
            && target.Vitals is { IsDead: false };
        var sameParty = _parties is not null && _parties.MembersOf(attacker.SessionId).Contains(target.SessionId);
        return PvpRules.CanAttack(
            _isSafe,
            attacker.Level,
            target.Level,
            bothAlive,
            sameParty,
            target.Pvp.StatusAt(now),
            attacker.ForcedTargetId == target.Id);
    }

    /// <summary>
    /// Um jogador acertou outro (golpe de ataque básico, dano ou debuff de
    /// skill): marca quem bateu por <see cref="PvpRules.FlagDuration"/>, se o
    /// alvo não tem karma (<see cref="PvpRules.FlagsAttacker"/>), põe os dois
    /// em combate, põe o alvo em <see cref="DamagedSessions"/> e envia o
    /// status novo de quem bateu, se mudou.
    /// </summary>
    private void OnPlayerHitPlayer(Entity attacker, Entity target, TimeSpan now)
    {
        if (PvpRules.FlagsAttacker(target.Pvp.StatusAt(now)))
        {
            attacker.Pvp.FlaggedUntil = now + PvpRules.FlagDuration;
        }

        attacker.LastCombatAt = now;
        target.LastCombatAt = now;
        if (!_damagedSessions.Contains(target.SessionId))
        {
            _damagedSessions.Add(target.SessionId);
        }

        UpdatePvpStatus(attacker, now);
    }

    /// <summary>
    /// Karma da morte por jogador: vítima <see cref="PvpStatus.Normal"/> no
    /// instante da morte soma o karma no matador (até o teto), põe a sessão
    /// dele em <see cref="KarmaChangedSessions"/> e envia o status novo dele.
    /// </summary>
    private void ApplyPvpKill(Entity killer, PvpStatus victimStatusAtDeath)
    {
        if (!killer.HasSession || !PvpRules.GivesKarma(victimStatusAtDeath))
        {
            return;
        }

        var before = killer.Pvp.Karma;
        killer.Pvp.Karma = PvpRules.AddKillKarma(before);
        if (killer.Pvp.Karma != before && !_karmaChangedSessions.Contains(killer.SessionId))
        {
            _karmaChangedSessions.Add(killer.SessionId);
        }

        UpdatePvpStatus(killer, _clock.Elapsed);
    }

    /// <summary>
    /// Fase do passo, logo depois dos efeitos vencidos: a marcação vencida de
    /// cada jogador sai e quem o vê recebe o <see cref="EntityPvpStatus"/>
    /// quando o status calculado muda.
    /// </summary>
    private void ExpirePvpFlags(TimeSpan now)
    {
        foreach (var entity in _entities)
        {
            if (!entity.HasSession)
            {
                continue;
            }

            if (entity.Pvp.FlaggedUntil is { } until && now >= until)
            {
                entity.Pvp.FlaggedUntil = null;
            }

            UpdatePvpStatus(entity, now);
        }
    }

    /// <summary>Envia o <see cref="EntityPvpStatus"/> a quem vê o jogador (inclusive ele) se o status mudou.</summary>
    private void UpdatePvpStatus(Entity entity, TimeSpan now)
    {
        if (!entity.HasSession)
        {
            return;
        }

        var status = entity.Pvp.StatusAt(now);
        if (status == entity.LastSentPvpStatus)
        {
            return;
        }

        entity.LastSentPvpStatus = status;
        SendToViewers(entity, new EntityPvpStatus(entity.Id, status));
    }
}
