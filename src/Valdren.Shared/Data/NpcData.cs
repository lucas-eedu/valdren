namespace Valdren.Shared.Data;

/// <summary>
/// Um NPC, lido de <c>data/npcs.json</c> (ver
/// <c>docs/tecnico/formato-de-dados.md</c>). A posição vem dos pontos
/// <c>npc</c> das zonas; o comportamento do diálogo fica no código (ver
/// <c>docs/tecnico/npcs-e-dialogos.md</c>).
/// </summary>
/// <param name="Id">Id fixo.</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="DialogId">Nó inicial do diálogo (id de <c>data/dialogs.json</c>).</param>
public sealed record NpcData(string Id, string Name, string DialogId);
