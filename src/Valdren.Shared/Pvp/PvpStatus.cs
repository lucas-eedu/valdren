namespace Valdren.Shared.Pvp;

/// <summary>
/// Status de PvP de um jogador, que dá a cor do nome (ver
/// <c>docs/tecnico/pvp.md</c>). Vai no <c>EntityPvpStatus</c>; os valores
/// são fixos no protocolo.
/// </summary>
public enum PvpStatus : byte
{
    /// <summary>Sem marcação e sem karma (nome branco).</summary>
    Normal = 0,

    /// <summary>Marcado por ter batido num jogador há pouco (nome roxo).</summary>
    Flagged = 1,

    /// <summary>Com karma, por ter matado um jogador não marcado (nome vermelho).</summary>
    Karma = 2,
}
