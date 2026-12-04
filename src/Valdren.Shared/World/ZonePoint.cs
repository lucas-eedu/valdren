namespace Valdren.Shared.World;

/// <summary>Tipo de um ponto marcado na camada <c>pontos</c> de uma zona.</summary>
public enum ZonePointType
{
    /// <summary>Ponto de entrada na zona (texto <c>entrada</c> no Tiled).</summary>
    Entry,

    /// <summary>Ponto de renascimento (texto <c>renascimento</c> no Tiled).</summary>
    Respawn,

    /// <summary>Ponto de surgimento de monstro (texto <c>monstro</c> no Tiled).</summary>
    Monster,

    /// <summary>Posição de um NPC (texto <c>npc</c> no Tiled).</summary>
    Npc,

    /// <summary>
    /// Lugar de um objetivo <c>ir_ate</c> de missão (texto <c>local</c> no
    /// Tiled): o jogador chega quando fica a até <see cref="ZonePoint.Radius"/> tiles.
    /// </summary>
    Local,

    /// <summary>Item de coleta de missão (texto <c>coleta</c> no Tiled), que reaparece depois de pego.</summary>
    Gather,
}

/// <summary>Ponto marcado numa zona, com posição em tiles.</summary>
/// <param name="X">Coluna do tile do ponto.</param>
/// <param name="Y">Fileira do tile do ponto.</param>
/// <param name="Type">Tipo do ponto.</param>
/// <param name="Id">
/// Identificador do conteúdo ligado ao ponto (monstro, NPC, lugar ou item).
/// Obrigatório para <see cref="ZonePointType.Monster"/>,
/// <see cref="ZonePointType.Npc"/>, <see cref="ZonePointType.Local"/> e
/// <see cref="ZonePointType.Gather"/>; <c>null</c> quando ausente nos demais tipos.
/// </param>
/// <param name="Quantity">
/// Quantos monstros o ponto mantém (propriedade <c>quantidade</c>, ≥ 1). Só
/// vale para <see cref="ZonePointType.Monster"/>; padrão 1.
/// </param>
/// <param name="Radius">
/// Raio, em tiles (Chebyshev, propriedade <c>raio</c>, ≥ 0): em
/// <see cref="ZonePointType.Monster"/>, onde os monstros surgem; em
/// <see cref="ZonePointType.Local"/>, a distância em que o jogador conta como
/// no lugar. Padrão 0.
/// </param>
/// <param name="Level">
/// Nível dos monstros do ponto (propriedade <c>nivel</c>, ≥ 1). Só vale para
/// <see cref="ZonePointType.Monster"/>; <c>null</c> é o menor nível da faixa
/// do monstro, resolvido no servidor.
/// </param>
/// <param name="RespawnSeconds">
/// Tempo, em segundos, para o item de coleta reaparecer depois de pego
/// (propriedade <c>reaparecimento</c>, ≥ 1). Só vale para
/// <see cref="ZonePointType.Gather"/>; 0 nos outros tipos.
/// </param>
public sealed record ZonePoint(
    int X,
    int Y,
    ZonePointType Type,
    string? Id,
    int Quantity = 1,
    int Radius = 0,
    int? Level = null,
    int RespawnSeconds = 0);
