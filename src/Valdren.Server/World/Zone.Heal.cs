using Valdren.Shared.Messages;

namespace Valdren.Server.World;

/// <summary>
/// Ação de diálogo <c>curar</c> do curandeiro do templo (ver
/// <c>docs/tecnico/npcs-e-dialogos.md</c>): vida e mana cheias, só fora de
/// combate, sem custo nem recarga (valores PROVISÓRIOS).
/// </summary>
public sealed partial class Zone
{
    /// <summary>
    /// Sessões curadas desde o <see cref="Step"/> anterior. Os pedidos de
    /// diálogo chegam antes do passo, e o passo limpa
    /// <see cref="StatusChangedSessions"/> no começo; por isso a cura fica
    /// aqui e entra na lista do passo depois da limpeza.
    /// </summary>
    private readonly List<long> _pendingHealed = [];

    /// <summary>
    /// Cura o jogador da sessão pelo NPC (ação <c>curar</c>). Sessão fora da
    /// zona ou jogador morto: ignorado, sem mensagem. Jogador em combate:
    /// <see cref="DialogRejected"/> com <see cref="DialogRejectReason.InCombat"/>
    /// e nada muda (o diálogo continua aberto no mesmo nó). Senão vida e mana
    /// voltam ao máximo e a sessão entra em <see cref="StatusChangedSessions"/>
    /// no próximo <see cref="Step"/>, que manda o <c>PlayerStatus</c>. Não envia
    /// <see cref="EntityHealed"/>.
    /// </summary>
    /// <param name="sessionId">Sessão do jogador.</param>
    /// <returns><c>true</c> quando curou (o diálogo fecha); <c>false</c> na recusa ou quando ignorado.</returns>
    public bool HealAtNpc(long sessionId)
    {
        if (!_bySession.TryGetValue(sessionId, out var player)
            || IsDeadPlayer(player)
            || player.Vitals is not { } vitals)
        {
            return false;
        }

        if (IsInCombat(player, _clock.Elapsed))
        {
            Send(player, new DialogRejected(DialogRejectReason.InCombat));
            return false;
        }

        vitals.RestoreFull();
        if (!_pendingHealed.Contains(sessionId))
        {
            _pendingHealed.Add(sessionId);
        }

        return true;
    }

    /// <summary>
    /// Restaura uma quantidade de vida e de mana do jogador da sessão (uso de
    /// consumível), sem passar do máximo, pelo mesmo caminho do
    /// <see cref="HealAtNpc"/>: vale em combate e em zona segura, e a sessão
    /// entra em <see cref="StatusChangedSessions"/> no próximo
    /// <see cref="Step"/>. Sessão fora da zona ou jogador morto: nada muda.
    /// Não envia <see cref="EntityHealed"/>.
    /// </summary>
    /// <param name="sessionId">Sessão do jogador.</param>
    /// <param name="hp">Vida a restaurar (≥ 0).</param>
    /// <param name="mp">Mana a restaurar (≥ 0).</param>
    /// <returns>A vida e a mana restauradas de fato.</returns>
    public (int Hp, int Mp) RestorePlayer(long sessionId, int hp, int mp)
    {
        if (!_bySession.TryGetValue(sessionId, out var player)
            || IsDeadPlayer(player)
            || player.Vitals is not { } vitals)
        {
            return (0, 0);
        }

        var restored = (vitals.Heal(hp), vitals.RestoreMp(mp));
        if (!_pendingHealed.Contains(sessionId))
        {
            _pendingHealed.Add(sessionId);
        }

        return restored;
    }

    /// <summary>
    /// Começo do passo, depois da limpeza de <see cref="StatusChangedSessions"/>:
    /// as curas desde o passo anterior entram na lista do passo (só de quem
    /// ainda está na zona).
    /// </summary>
    private void RollHealed()
    {
        foreach (var sessionId in _pendingHealed)
        {
            if (_bySession.TryGetValue(sessionId, out var entity))
            {
                MarkStatusChanged(entity);
            }
        }

        _pendingHealed.Clear();
    }
}
