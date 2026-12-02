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
}

/// <summary>Ponto marcado numa zona, com posição em tiles.</summary>
/// <param name="X">Coluna do tile do ponto.</param>
/// <param name="Y">Fileira do tile do ponto.</param>
/// <param name="Type">Tipo do ponto.</param>
/// <param name="Id">
/// Identificador do conteúdo ligado ao ponto (monstro ou NPC). Obrigatório para
/// <see cref="ZonePointType.Monster"/> e <see cref="ZonePointType.Npc"/>;
/// <c>null</c> quando ausente nos demais tipos.
/// </param>
public sealed record ZonePoint(int X, int Y, ZonePointType Type, string? Id);
