namespace Valdren.Shared.Data;

/// <summary>
/// Categoria de uma missão (campo <c>category</c>; nomes no JSON em
/// <see cref="GameDataLoader.QuestCategoryNames"/>, na ordem deste enum).
/// </summary>
public enum QuestCategory
{
    /// <summary><c>principal</c>: missão da história.</summary>
    Main,

    /// <summary><c>secundaria</c>: missão opcional.</summary>
    Side,

    /// <summary><c>repetivel</c>: pode ser aceita de novo depois de entregue.</summary>
    Repeatable,
}

/// <summary>
/// Tipo de um objetivo de missão (campo <c>type</c> do objetivo; nomes no
/// JSON em <see cref="GameDataLoader.QuestObjectiveTypeNames"/>, na ordem
/// deste enum). Os cinco tipos são **decididos** em
/// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>.
/// </summary>
public enum QuestObjectiveType
{
    /// <summary><c>falar</c>: conversar com um NPC.</summary>
    Talk,

    /// <summary><c>derrotar</c>: abater uma quantidade de um monstro.</summary>
    Defeat,

    /// <summary><c>coletar</c>: ter uma quantidade de um item de missão no inventário.</summary>
    Collect,

    /// <summary><c>ir_ate</c>: chegar a um ponto <c>local</c> do mapa.</summary>
    GoTo,

    /// <summary><c>chefe</c>: abater um chefe (monstro com <c>boss</c>).</summary>
    Boss,
}

/// <summary>Uma entrada de queda de item de missão (<c>drops</c> de um objetivo <c>coletar</c>).</summary>
/// <param name="MonsterId">Id do monstro em <c>data/monsters.json</c>.</param>
/// <param name="ChancePercent">Chance de cair 1 unidade a cada abate, de 1 a 100.</param>
public sealed record QuestDropData(string MonsterId, int ChancePercent);

/// <summary>
/// Um objetivo de missão, lido de <c>objectives</c> em <c>data/quests.json</c>
/// (ver <c>docs/tecnico/missoes.md</c>). Só os campos do tipo são preenchidos.
/// </summary>
/// <param name="Type">Tipo do objetivo.</param>
/// <param name="NpcId">NPC de <c>falar</c>; <c>null</c> nos outros tipos.</param>
/// <param name="MonsterId">Monstro de <c>derrotar</c> e <c>chefe</c>; <c>null</c> nos outros tipos.</param>
/// <param name="ItemId">Item de <c>coletar</c>; <c>null</c> nos outros tipos.</param>
/// <param name="LocalId">Ponto <c>local</c> de <c>ir_ate</c>; <c>null</c> nos outros tipos.</param>
/// <param name="Count">
/// Quantidade pedida: a do arquivo em <c>derrotar</c> e <c>coletar</c>; 1 em
/// <c>falar</c>, <c>ir_ate</c> e <c>chefe</c>.
/// </param>
/// <param name="Drops">Quedas de <c>coletar</c>; nulo é nenhuma.</param>
public sealed record QuestObjectiveData(
    QuestObjectiveType Type,
    string? NpcId = null,
    string? MonsterId = null,
    string? ItemId = null,
    string? LocalId = null,
    int Count = 1,
    IReadOnlyList<QuestDropData>? Drops = null)
{
    /// <summary>As quedas; vazia quando <see cref="Drops"/> é nulo.</summary>
    public IReadOnlyList<QuestDropData> DropsOrEmpty => Drops ?? [];
}

/// <summary>Um item de recompensa de missão (<c>rewards.items</c>).</summary>
/// <param name="ItemId">Id do item em <c>data/items.json</c> (nunca do tipo <c>missao</c>).</param>
/// <param name="Quantity">Quantidade, pelo menos 1.</param>
/// <param name="ClassId">
/// Classe que recebe o item (id de <c>data/classes.json</c>); <c>null</c> é
/// toda classe. Na entrega só entram os itens sem classe ou da classe do personagem.
/// </param>
public sealed record QuestRewardItemData(string ItemId, int Quantity, string? ClassId = null);

/// <summary>
/// Recompensa de uma missão (<c>rewards</c> em <c>data/quests.json</c>),
/// dada na entrega (ver <c>docs/tecnico/missoes.md</c>).
/// </summary>
/// <param name="Experience">Experiência, 0 ou mais (sem redução por nível).</param>
/// <param name="Items">Itens, na ordem do arquivo; vazia é nenhum.</param>
public sealed record QuestRewardData(long Experience, IReadOnlyList<QuestRewardItemData> Items)
{
    /// <summary>Sem recompensa: experiência 0 e nenhum item.</summary>
    public static QuestRewardData None { get; } = new(0, []);
}

/// <summary>
/// Uma missão, lida de <c>data/quests.json</c> (ver
/// <c>docs/tecnico/missoes.md</c> e <c>docs/tecnico/formato-de-dados.md</c>).
/// </summary>
/// <param name="Id">Id fixo.</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="Category">Categoria.</param>
/// <param name="OfferText">Texto da oferta.</param>
/// <param name="ProgressText">Texto do andamento.</param>
/// <param name="CompletionText">Texto da conclusão.</param>
/// <param name="GiverNpcId">NPC que dá a missão.</param>
/// <param name="ReceiverNpcId">NPC que recebe a entrega.</param>
/// <param name="MinLevel">Nível mínimo para aceitar (1 a 30).</param>
/// <param name="RequiredQuests">Missões que precisam estar concluídas; vazia é nenhuma.</param>
/// <param name="Objectives">Objetivos, na ordem do arquivo; pelo menos um.</param>
/// <param name="Rewards">Recompensa da entrega; nula é nenhuma.</param>
public sealed record QuestData(
    string Id,
    string Name,
    QuestCategory Category,
    string OfferText,
    string ProgressText,
    string CompletionText,
    string GiverNpcId,
    string ReceiverNpcId,
    int MinLevel,
    IReadOnlyList<string> RequiredQuests,
    IReadOnlyList<QuestObjectiveData> Objectives,
    QuestRewardData? Rewards = null)
{
    /// <summary>Se a missão pode ser aceita de novo depois de entregue.</summary>
    public bool IsRepeatable => Category == QuestCategory.Repeatable;

    /// <summary>A recompensa; <see cref="QuestRewardData.None"/> quando <see cref="Rewards"/> é nulo.</summary>
    public QuestRewardData RewardsOrNone => Rewards ?? QuestRewardData.None;
}
