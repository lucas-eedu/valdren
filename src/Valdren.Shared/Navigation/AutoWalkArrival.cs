using Valdren.Shared.Combat;
using Valdren.Shared.Dialogs;

namespace Valdren.Shared.Navigation;

/// <summary>
/// Escolha do NPC com quem conversar quando a caminhada automática chega a um
/// destino de NPC (ver <c>docs/tecnico/caminhada-automatica.md</c>). A conversa
/// sai pelo mesmo <c>InteractWithEntity</c> da tecla F. Função pura, sem Godot.
/// </summary>
public static class AutoWalkArrival
{
    /// <summary>
    /// Distância máxima, em tiles (Chebyshev), entre o ponto <c>npc</c> e o
    /// boneco do NPC procurado. PROVISÓRIO: 1 (tolera pequena diferença sem
    /// pegar outro NPC).
    /// </summary>
    public const int NpcSearchTiles = 1;

    /// <summary>
    /// O id do NPC a interagir, ou <c>null</c>: o boneco NPC mais próximo do
    /// ponto (no tile dele ou a até <see cref="NpcSearchTiles"/>, com o
    /// desempate de <see cref="NpcInteraction.Nearest"/>), desde que o próprio
    /// jogador esteja a até <see cref="NpcInteraction.RangeTiles"/> dele (para
    /// o servidor não recusar).
    /// </summary>
    /// <param name="npcX">Coluna do ponto <c>npc</c> do destino.</param>
    /// <param name="npcY">Linha do ponto <c>npc</c> do destino.</param>
    /// <param name="selfX">Coluna do tile do próprio jogador.</param>
    /// <param name="selfY">Linha do tile do próprio jogador.</param>
    /// <param name="npcs">Bonecos NPC à vista.</param>
    public static int? PickNpc(int npcX, int npcY, int selfX, int selfY, IEnumerable<TargetCandidate> npcs)
    {
        ArgumentNullException.ThrowIfNull(npcs);

        var list = npcs.ToArray();
        if (NpcInteraction.Nearest(npcX, npcY, list, NpcSearchTiles) is not { } id)
        {
            return null;
        }

        var npc = list.First(c => c.EntityId == id);
        return NpcInteraction.InRange(selfX, selfY, npc.X, npc.Y, NpcInteraction.RangeTiles) ? id : null;
    }
}
