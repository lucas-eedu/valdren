using Valdren.Shared.Data;

namespace Valdren.Server.World;

/// <summary>
/// Recompensa de uma missão entregue, à espera do <see cref="Valdren.Server.GameStep"/>:
/// os itens já entraram no inventário; a experiência é somada pelo passo
/// (ver <c>docs/tecnico/missoes.md</c>).
/// </summary>
/// <param name="SessionId">Sessão do jogador que entregou.</param>
/// <param name="QuestId">Id da missão.</param>
/// <param name="Experience">Experiência da recompensa, sem redução.</param>
/// <param name="Items">Itens da recompensa que entraram (os da classe do personagem e os sem classe), na ordem do arquivo.</param>
public readonly record struct QuestReward(
    long SessionId, string QuestId, long Experience, IReadOnlyList<QuestRewardItemData> Items);
