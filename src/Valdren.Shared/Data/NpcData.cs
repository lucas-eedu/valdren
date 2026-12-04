namespace Valdren.Shared.Data;

/// <summary>
/// Um NPC, lido de <c>data/npcs.json</c> (ver
/// <c>docs/tecnico/formato-de-dados.md</c>). A posição vem dos pontos
/// <c>npc</c> das zonas; o comportamento do diálogo fica no código (ver
/// <c>docs/tecnico/npcs-e-dialogos.md</c>). O tipo (<see cref="NpcKind"/>)
/// fica só nos dados: na rede todo NPC é <c>EntityKind.Npc</c>.
/// </summary>
/// <param name="Id">Id fixo.</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="DialogId">Nó inicial do diálogo (id de <c>data/dialogs.json</c>).</param>
/// <param name="Kind">Tipo do NPC (campo <c>kind</c>); padrão <see cref="NpcKind.Person"/>.</param>
/// <param name="Appearance">
/// Aparência do boneco (campo <c>appearance</c>, só em <see cref="NpcKind.Person"/>),
/// ou <c>null</c> (o cliente desenha o círculo). Só o cliente usa.
/// </param>
public sealed record NpcData(
    string Id, string Name, string DialogId, NpcKind Kind = NpcKind.Person, NpcAppearance? Appearance = null);
