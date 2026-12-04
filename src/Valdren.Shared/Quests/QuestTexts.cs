using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Quests;

/// <summary>
/// Textos, em português, do rastreador, do diário e dos avisos de missão no
/// cliente. PROVISÓRIOS (ver
/// <c>docs/design/2026-12-02-valores-provisorios-interface-de-missoes.md</c>).
/// Missão, NPC, monstro ou item que o cliente não conhece aparece pelo id.
/// </summary>
public static class QuestTexts
{
    /// <summary>Título do diário.</summary>
    public const string JournalTitle = "Diário de missões";

    /// <summary>Diário sem missão ativa.</summary>
    public const string JournalEmpty = "Nenhuma missão ativa.";

    /// <summary>Botão de abandonar, no diário.</summary>
    public const string AbandonButton = "Abandonar";

    /// <summary>Marcador de missão disponível, acima do NPC e no minimapa.</summary>
    public const string AvailableMarker = "!";

    /// <summary>Marcador de missão pronta para entregar, acima do NPC e no minimapa.</summary>
    public const string DeliverableMarker = "?";

    /// <summary>Texto do marcador; vazio em <see cref="QuestMarker.None"/>.</summary>
    public static string Marker(QuestMarker marker) => marker switch
    {
        QuestMarker.Available => AvailableMarker,
        QuestMarker.Deliverable => DeliverableMarker,
        _ => string.Empty,
    };

    /// <summary>Nome da missão; o id quando o cliente não a conhece.</summary>
    public static string QuestName(string? questId, GameData? data) =>
        data is not null && data.TryGetQuest(questId, out var quest) ? quest.Name : questId ?? string.Empty;

    /// <summary>Nome da categoria.</summary>
    public static string Category(QuestCategory category) => category switch
    {
        QuestCategory.Main => "Principal",
        QuestCategory.Side => "Secundária",
        QuestCategory.Repeatable => "Repetível",
        _ => category.ToString(),
    };

    /// <summary>
    /// Linha de um objetivo com o progresso. O valor é mostrado entre 0 e a
    /// quantidade pedida.
    /// </summary>
    /// <param name="objective">Objetivo, de <c>data/quests.json</c>.</param>
    /// <param name="value">Valor do progresso recebido do servidor.</param>
    /// <param name="data">Dados do cliente, para os nomes; nulo usa os ids.</param>
    public static string Objective(QuestObjectiveData objective, int value, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(objective);
        var count = Math.Max(objective.Count, 1);
        var shown = Math.Clamp(value, 0, count);
        var done = shown >= count;
        return objective.Type switch
        {
            QuestObjectiveType.Talk => Done($"Falar com {NpcName(objective.NpcId, data)}", done),
            QuestObjectiveType.Defeat => $"Derrotar {MonsterName(objective.MonsterId, data)}: {shown}/{count}",
            QuestObjectiveType.Collect => $"Obter {ItemName(objective.ItemId, data)}: {shown}/{count}",
            QuestObjectiveType.GoTo => Done("Chegar ao lugar marcado no mapa", done),
            QuestObjectiveType.Boss => Done($"Derrotar {MonsterName(objective.MonsterId, data)}", done),
            _ => $"{shown}/{count}",
        };
    }

    /// <summary>Linhas dos objetivos da missão, na ordem, com o progresso dado (valor ausente é 0).</summary>
    public static IReadOnlyList<string> Objectives(QuestData quest, IReadOnlyList<int> progress, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(progress);
        var lines = new string[quest.Objectives.Count];
        for (var i = 0; i < lines.Length; i++)
        {
            lines[i] = Objective(quest.Objectives[i], i < progress.Count ? progress[i] : 0, data);
        }

        return lines;
    }

    /// <summary>Linha da missão com todos os objetivos cumpridos.</summary>
    public static string ReadyToDeliver(QuestData quest, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(quest);
        return $"Pronta: fale com {NpcName(quest.ReceiverNpcId, data)}.";
    }

    /// <summary>
    /// Próximo passo da missão, para o painel da missão atual (#234): a linha
    /// do primeiro objetivo incompleto, com o mesmo texto de
    /// <see cref="Objective"/>, ou <see cref="ReadyToDeliver"/> quando todos
    /// estão cumpridos (valor ausente conta como 0).
    /// </summary>
    public static string NextStep(QuestData quest, IReadOnlyList<int> progress, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(progress);
        for (var i = 0; i < quest.Objectives.Count; i++)
        {
            var value = i < progress.Count ? progress[i] : 0;
            if (value < quest.Objectives[i].Count)
            {
                return Objective(quest.Objectives[i], value, data);
            }
        }

        return ReadyToDeliver(quest, data);
    }

    /// <summary>Aviso do aceite.</summary>
    public static string Accepted(string questName) => $"Missão aceita: {questName}.";

    /// <summary>Aviso do objetivo cumprido.</summary>
    public static string ObjectiveDone(string questName) => $"{questName}: objetivo cumprido.";

    /// <summary>Aviso da entrega, antes da recompensa.</summary>
    public static string Completed(string questName) => $"Missão concluída: {questName}.";

    /// <summary>Aviso do abandono.</summary>
    public static string Abandoned(string questName) => $"Missão abandonada: {questName}.";

    /// <summary>Pergunta da confirmação de abandono.</summary>
    public static string AbandonConfirm(string questName) =>
        $"Abandonar {questName}? Os itens desta missão saem do inventário.";

    /// <summary>
    /// Aviso da entrega com a recompensa (<see cref="QuestRewarded"/>): só as
    /// partes que existem; sem experiência e sem itens, igual a <see cref="Completed"/>.
    /// </summary>
    public static string Rewarded(QuestRewarded message, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(message);
        var parts = new List<string>();
        if (message.Experience > 0)
        {
            parts.Add($"{message.Experience} de experiência");
        }

        foreach (var item in message.Items ?? [])
        {
            if (item is not null && item.Quantity > 0)
            {
                parts.Add($"{item.Quantity}× {ItemName(item.ItemId, data)}");
            }
        }

        var completed = Completed(QuestName(message.QuestId, data));
        return parts.Count == 0 ? completed : $"{completed} Recompensa: {string.Join(", ", parts)}.";
    }

    /// <summary>Texto da recusa do pedido de missão (<see cref="QuestRejected"/>).</summary>
    public static string Rejected(QuestRejectReason reason) => reason switch
    {
        QuestRejectReason.OutOfRange => "Chegue mais perto.",
        QuestRejectReason.WrongNpc => "Este não é o NPC desta missão.",
        QuestRejectReason.AlreadyActive => "Esta missão já está ativa.",
        QuestRejectReason.AlreadyCompleted => "Você já concluiu esta missão.",
        QuestRejectReason.LevelTooLow => "Seu nível ainda não basta para esta missão.",
        QuestRejectReason.MissingPrerequisite => "Conclua as missões anteriores primeiro.",
        QuestRejectReason.TooManyActive => "Você já tem missões demais. Abandone uma no diário (L).",
        QuestRejectReason.NotActive => "Esta missão não está ativa.",
        QuestRejectReason.ObjectivesIncomplete => "Os objetivos ainda não foram cumpridos.",
        QuestRejectReason.InventoryFull => "Inventário cheio: libere espaço para a recompensa.",
        _ => "Não foi possível concluir o pedido da missão.",
    };

    /// <summary>Texto da recusa de pegar o item de coleta (<see cref="GatherRejected"/>).</summary>
    public static string GatherRejected(GatherRejectReason reason) => reason switch
    {
        GatherRejectReason.OutOfRange => "Chegue mais perto para pegar.",
        GatherRejectReason.NotNeeded => "Você não precisa disto agora.",
        GatherRejectReason.InventoryFull => "Inventário cheio.",
        GatherRejectReason.NotYours => "Este item não é seu.",
        _ => "Não foi possível pegar.",
    };

    private static string Done(string text, bool done) => done ? $"{text} (feito)" : text;

    private static string NpcName(string? id, GameData? data) =>
        data is not null && data.TryGetNpc(id, out var npc) ? npc.Name : id ?? string.Empty;

    private static string MonsterName(string? id, GameData? data) =>
        data is not null && data.TryGetMonster(id, out var monster) ? monster.Name : id ?? string.Empty;

    private static string ItemName(string? id, GameData? data) =>
        data is not null && data.TryGetItem(id, out var item) ? item.Name : id ?? string.Empty;
}
