namespace Valdren.Shared.Data;

/// <summary>
/// Tipo de um NPC, lido do campo opcional <c>kind</c> de
/// <c>data/npcs.json</c> (<c>pessoa</c> ou <c>quadro</c>; ausente é
/// <c>pessoa</c>). Fica só nos dados: na rede todo NPC continua
/// <c>EntityKind.Npc</c>.
/// </summary>
public enum NpcKind
{
    /// <summary>Uma pessoa (<c>pessoa</c>), o padrão.</summary>
    Person = 0,

    /// <summary>
    /// Um quadro de avisos (<c>quadro</c>): NPC sem corpo que só dá
    /// missões <c>repetivel</c> (conferido na carga).
    /// </summary>
    NoticeBoard = 1,
}
