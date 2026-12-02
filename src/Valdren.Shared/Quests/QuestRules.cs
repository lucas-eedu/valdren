using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Quests;

/// <summary>Uma mudança de valor de objetivo, para virar <see cref="QuestProgress"/>.</summary>
/// <param name="QuestId">Id da missão.</param>
/// <param name="ObjectiveIndex">Posição do objetivo.</param>
/// <param name="Value">Valor novo.</param>
/// <param name="CompletionChanged">Se o objetivo passou de incompleto a completo, ou o contrário.</param>
public readonly record struct QuestProgressChange(string QuestId, int ObjectiveIndex, int Value, bool CompletionChanged);

/// <summary>
/// Regras puras das missões (ver <c>docs/tecnico/missoes.md</c>), sem
/// relógio, rede nem banco: aceitar e entregar (ordem das recusas),
/// visibilidade das escolhas, marcador do NPC, avanço dos objetivos e o
/// progresso de <c>coletar</c> pelo inventário. Iguais no servidor e no cliente.
/// </summary>
public static class QuestRules
{
    /// <summary>
    /// Máximo de missões ativas ao mesmo tempo. PROVISÓRIO: fixado na issue
    /// 6.2 (ver <c>docs/design/2026-12-02-valores-provisorios-missoes.md</c>).
    /// </summary>
    public const int MaxActive = 20;

    /// <summary>
    /// Confere se o personagem pode aceitar a missão do NPC, nesta ordem:
    /// missão inexistente, NPC longe demais, NPC que não dá a missão, já
    /// ativa, concluída e não repetível, nível abaixo do mínimo, pré-requisito
    /// não concluído e o limite de <see cref="MaxActive"/> ativas.
    /// </summary>
    /// <param name="quest">Missão resolvida pelo id; nula se o id não existe.</param>
    /// <param name="npcId">Id do NPC (de <c>data/npcs.json</c>) com quem o jogador fala.</param>
    /// <param name="distanceTiles">Distância (Chebyshev) ao NPC; <see cref="int.MaxValue"/> com NPC fora da zona.</param>
    /// <param name="rangeTiles">Alcance da conversa com NPC.</param>
    /// <param name="level">Nível do personagem.</param>
    /// <param name="log">Missões do personagem.</param>
    /// <returns><c>null</c> quando pode aceitar; senão, o motivo da recusa.</returns>
    public static QuestRejectReason? CheckAccept(
        QuestData? quest, string? npcId, int distanceTiles, int rangeTiles, int level, QuestLog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        if (quest is null)
        {
            return QuestRejectReason.UnknownQuest;
        }

        if (distanceTiles > rangeTiles)
        {
            return QuestRejectReason.OutOfRange;
        }

        return OfferProblem(quest, npcId, level, log)
            ?? (log.ActiveCount >= MaxActive ? QuestRejectReason.TooManyActive : null);
    }

    /// <summary>
    /// Confere se o personagem pode entregar a missão ao NPC, nesta ordem:
    /// missão inexistente, NPC longe demais, NPC que não recebe a missão,
    /// missão não ativa e objetivo incompleto.
    /// </summary>
    /// <param name="quest">Missão resolvida pelo id; nula se o id não existe.</param>
    /// <param name="npcId">Id do NPC com quem o jogador fala.</param>
    /// <param name="distanceTiles">Distância (Chebyshev) ao NPC.</param>
    /// <param name="rangeTiles">Alcance da conversa com NPC.</param>
    /// <param name="log">Missões do personagem.</param>
    /// <returns><c>null</c> quando pode entregar; senão, o motivo da recusa.</returns>
    public static QuestRejectReason? CheckDeliver(
        QuestData? quest, string? npcId, int distanceTiles, int rangeTiles, QuestLog log)
    {
        ArgumentNullException.ThrowIfNull(log);

        if (quest is null)
        {
            return QuestRejectReason.UnknownQuest;
        }

        if (distanceTiles > rangeTiles)
        {
            return QuestRejectReason.OutOfRange;
        }

        return DeliverProblem(quest, npcId, log);
    }

    /// <summary>
    /// A troca de itens da entrega (regra 7, depois de <see cref="CheckDeliver"/>):
    /// as retiradas são a quantidade pedida de cada item de <c>coletar</c>, na
    /// ordem dos objetivos; as adições são os itens da recompensa para a
    /// classe (<see cref="RewardItemsFor"/>), na ordem do arquivo. A entrega
    /// só acontece se o inventário comporta as duas juntas
    /// (<c>Inventory.TryExchange</c>); senão a recusa é
    /// <see cref="QuestRejectReason.InventoryFull"/>.
    /// </summary>
    /// <param name="quest">A missão.</param>
    /// <param name="classId">Classe do personagem; nula é personagem sem classe.</param>
    public static (IReadOnlyList<(string ItemId, int Quantity)> Remove, IReadOnlyList<(string ItemId, int Quantity)> Add)
        DeliveryExchange(QuestData quest, string? classId)
    {
        ArgumentNullException.ThrowIfNull(quest);

        var remove = new List<(string, int)>();
        foreach (var objective in quest.Objectives)
        {
            if (objective.Type == QuestObjectiveType.Collect && objective.ItemId is { } itemId)
            {
                remove.Add((itemId, objective.Count));
            }
        }

        var add = RewardItemsFor(quest, classId).Select(i => (i.ItemId, i.Quantity)).ToArray();
        return (remove, add);
    }

    /// <summary>
    /// Os itens da recompensa que a classe recebe, na ordem do arquivo: os
    /// sem <c>classId</c> e os com <c>classId</c> igual (ordinal) ao da
    /// classe. Personagem sem classe recebe só os sem <c>classId</c>.
    /// </summary>
    /// <param name="quest">A missão.</param>
    /// <param name="classId">Classe do personagem; nula é personagem sem classe.</param>
    public static IReadOnlyList<QuestRewardItemData> RewardItemsFor(QuestData quest, string? classId)
    {
        ArgumentNullException.ThrowIfNull(quest);

        return quest.RewardsOrNone.Items
            .Where(i => i.ClassId is null || (classId is not null && string.Equals(i.ClassId, classId, StringComparison.Ordinal)))
            .ToArray();
    }

    /// <summary>
    /// Se a escolha de aceitar a missão aparece: as regras de
    /// <see cref="CheckAccept"/> menos o alcance e o limite de ativas (com 20
    /// ativas a escolha aparece e a recusa é <see cref="QuestRejectReason.TooManyActive"/>).
    /// </summary>
    public static bool CanOfferAccept(QuestData? quest, string? npcId, int level, QuestLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        return quest is not null && OfferProblem(quest, npcId, level, log) is null;
    }

    /// <summary>Se a escolha de entregar a missão aparece: as regras de <see cref="CheckDeliver"/> menos o alcance.</summary>
    public static bool CanOfferDeliver(QuestData? quest, string? npcId, QuestLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        return quest is not null && DeliverProblem(quest, npcId, log) is null;
    }

    /// <summary>
    /// Marcador do NPC para o personagem: <see cref="QuestMarker.Deliverable"/>
    /// se ele recebe alguma missão ativa com todos os objetivos completos;
    /// senão <see cref="QuestMarker.Available"/> se ele dá alguma missão cuja
    /// escolha de aceitar estaria visível (<see cref="CanOfferAccept"/>); senão
    /// <see cref="QuestMarker.None"/>.
    /// </summary>
    /// <param name="data">Dados do jogo (as missões).</param>
    /// <param name="npcId">Id do NPC.</param>
    /// <param name="level">Nível do personagem.</param>
    /// <param name="log">Missões do personagem.</param>
    public static QuestMarker MarkerFor(GameData data, string npcId, int level, QuestLog log)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(npcId);
        ArgumentNullException.ThrowIfNull(log);

        var available = false;
        foreach (var quest in data.Quests)
        {
            if (CanOfferDeliver(quest, npcId, log))
            {
                return QuestMarker.Deliverable;
            }

            available |= CanOfferAccept(quest, npcId, level, log);
        }

        return available ? QuestMarker.Available : QuestMarker.None;
    }

    /// <summary>
    /// Progresso inicial da missão aceita: 0 em cada objetivo, menos os de
    /// <c>coletar</c>, que vêm do inventário (<see cref="CollectValue"/>).
    /// </summary>
    /// <param name="quest">A missão.</param>
    /// <param name="countOf">Quantidade do item no inventário.</param>
    public static int[] InitialProgress(QuestData quest, Func<string, int> countOf)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(countOf);

        var progress = new int[quest.Objectives.Count];
        for (var i = 0; i < progress.Length; i++)
        {
            var objective = quest.Objectives[i];
            if (objective.Type == QuestObjectiveType.Collect && objective.ItemId is { } itemId)
            {
                progress[i] = CollectValue(objective, countOf(itemId));
            }
        }

        return progress;
    }

    /// <summary>Progresso de <c>coletar</c>: a quantidade no inventário, até o pedido (nunca negativo).</summary>
    public static int CollectValue(QuestObjectiveData objective, int countInInventory)
    {
        ArgumentNullException.ThrowIfNull(objective);
        return Math.Clamp(countInInventory, 0, objective.Count);
    }

    /// <summary>Se o objetivo está completo com o valor dado.</summary>
    public static bool IsObjectiveComplete(QuestObjectiveData objective, int value)
    {
        ArgumentNullException.ThrowIfNull(objective);
        return value >= objective.Count;
    }

    /// <summary>Se todos os objetivos estão completos (progresso de tamanho errado: não).</summary>
    public static bool IsComplete(QuestData quest, IReadOnlyList<int> progress)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(progress);

        if (progress.Count != quest.Objectives.Count)
        {
            return false;
        }

        for (var i = 0; i < progress.Count; i++)
        {
            if (!IsObjectiveComplete(quest.Objectives[i], progress[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Avança em 1 cada objetivo incompleto das missões ativas que casa com o
    /// filtro (nunca passa da quantidade pedida). Vale para <c>falar</c>,
    /// <c>derrotar</c>, <c>ir_ate</c> e <c>chefe</c>; <c>coletar</c> segue o
    /// inventário (<see cref="RecountCollect"/>) e nunca casa aqui.
    /// </summary>
    /// <param name="data">Dados do jogo (as missões).</param>
    /// <param name="log">Missões do personagem; muda aqui.</param>
    /// <param name="matches">Filtro dos objetivos.</param>
    /// <returns>As mudanças, em ordem ordinal de missão e de objetivo.</returns>
    public static IReadOnlyList<QuestProgressChange> Advance(
        GameData data, QuestLog log, Func<QuestObjectiveData, bool> matches)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(matches);

        var changes = new List<QuestProgressChange>();
        foreach (var questId in log.ActiveIds)
        {
            if (!data.TryGetQuest(questId, out var quest) || !log.TryGetProgress(questId, out var progress))
            {
                continue;
            }

            for (var i = 0; i < quest.Objectives.Count && i < progress.Count; i++)
            {
                var objective = quest.Objectives[i];
                if (objective.Type == QuestObjectiveType.Collect
                    || IsObjectiveComplete(objective, progress[i])
                    || !matches(objective))
                {
                    continue;
                }

                var value = Math.Min(progress[i] + 1, objective.Count);
                if (log.SetProgress(questId, i, value))
                {
                    changes.Add(new QuestProgressChange(questId, i, value, IsObjectiveComplete(objective, value)));
                }
            }
        }

        return changes;
    }

    /// <summary>
    /// Recalcula os objetivos de <c>coletar</c> do item em todas as missões
    /// ativas pela quantidade no inventário (pode subir ou descer).
    /// </summary>
    /// <param name="data">Dados do jogo (as missões).</param>
    /// <param name="log">Missões do personagem; muda aqui.</param>
    /// <param name="itemId">Item cuja quantidade mudou.</param>
    /// <param name="countInInventory">Quantidade atual no inventário.</param>
    /// <returns>As mudanças, em ordem ordinal de missão e de objetivo.</returns>
    public static IReadOnlyList<QuestProgressChange> RecountCollect(
        GameData data, QuestLog log, string itemId, int countInInventory)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(itemId);

        var changes = new List<QuestProgressChange>();
        foreach (var questId in log.ActiveIds)
        {
            if (!data.TryGetQuest(questId, out var quest) || !log.TryGetProgress(questId, out var progress))
            {
                continue;
            }

            for (var i = 0; i < quest.Objectives.Count && i < progress.Count; i++)
            {
                var objective = quest.Objectives[i];
                if (objective.Type != QuestObjectiveType.Collect
                    || !string.Equals(objective.ItemId, itemId, StringComparison.Ordinal))
                {
                    continue;
                }

                var before = progress[i];
                var value = CollectValue(objective, countInInventory);
                if (log.SetProgress(questId, i, value))
                {
                    changes.Add(new QuestProgressChange(
                        questId,
                        i,
                        value,
                        IsObjectiveComplete(objective, before) != IsObjectiveComplete(objective, value)));
                }
            }
        }

        return changes;
    }

    /// <summary>
    /// Se alguma missão ativa tem um objetivo <c>coletar</c> incompleto do
    /// item (o que libera pegar o item de coleta).
    /// </summary>
    public static bool NeedsItem(GameData data, QuestLog log, string itemId)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(log);

        foreach (var questId in log.ActiveIds)
        {
            if (!data.TryGetQuest(questId, out var quest) || !log.TryGetProgress(questId, out var progress))
            {
                continue;
            }

            for (var i = 0; i < quest.Objectives.Count && i < progress.Count; i++)
            {
                var objective = quest.Objectives[i];
                if (objective.Type == QuestObjectiveType.Collect
                    && string.Equals(objective.ItemId, itemId, StringComparison.Ordinal)
                    && !IsObjectiveComplete(objective, progress[i]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// As chances de queda do monstro para o personagem: uma por objetivo
    /// <c>coletar</c> incompleto de missão ativa com uma entrada em
    /// <c>drops</c> para o monstro, em ordem ordinal de missão e de objetivo.
    /// </summary>
    /// <returns>Pares (item, chance em porcentagem).</returns>
    public static IReadOnlyList<(string ItemId, int ChancePercent)> DropChances(
        GameData data, QuestLog log, string monsterId)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(log);

        var chances = new List<(string, int)>();
        foreach (var questId in log.ActiveIds)
        {
            if (!data.TryGetQuest(questId, out var quest) || !log.TryGetProgress(questId, out var progress))
            {
                continue;
            }

            for (var i = 0; i < quest.Objectives.Count && i < progress.Count; i++)
            {
                var objective = quest.Objectives[i];
                if (objective.Type != QuestObjectiveType.Collect
                    || objective.ItemId is not { } itemId
                    || IsObjectiveComplete(objective, progress[i]))
                {
                    continue;
                }

                foreach (var drop in objective.DropsOrEmpty)
                {
                    if (string.Equals(drop.MonsterId, monsterId, StringComparison.Ordinal))
                    {
                        chances.Add((itemId, drop.ChancePercent));
                    }
                }
            }
        }

        return chances;
    }

    /// <summary>
    /// Normaliza um progresso carregado do banco: tamanho diferente do número
    /// de objetivos volta a zero; cada valor fica entre 0 e a quantidade
    /// pedida; <c>coletar</c> é recalculado pelo inventário.
    /// </summary>
    /// <param name="quest">A missão.</param>
    /// <param name="saved">Progresso salvo.</param>
    /// <param name="countOf">Quantidade do item no inventário.</param>
    /// <param name="reset">Se o progresso voltou a zero por tamanho errado.</param>
    public static int[] Normalize(QuestData quest, IReadOnlyList<int> saved, Func<string, int> countOf, out bool reset)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(countOf);

        reset = saved.Count != quest.Objectives.Count;
        var progress = new int[quest.Objectives.Count];
        for (var i = 0; i < progress.Length; i++)
        {
            var objective = quest.Objectives[i];
            if (objective.Type == QuestObjectiveType.Collect && objective.ItemId is { } itemId)
            {
                progress[i] = CollectValue(objective, countOf(itemId));
            }
            else if (!reset)
            {
                progress[i] = Math.Clamp(saved[i], 0, objective.Count);
            }
        }

        return progress;
    }

    /// <summary>Regras 4 a 8 de aceitar (sem alcance nem limite).</summary>
    private static QuestRejectReason? OfferProblem(QuestData quest, string? npcId, int level, QuestLog log)
    {
        if (!string.Equals(quest.GiverNpcId, npcId, StringComparison.Ordinal))
        {
            return QuestRejectReason.WrongNpc;
        }

        if (log.IsActive(quest.Id))
        {
            return QuestRejectReason.AlreadyActive;
        }

        if (log.IsCompleted(quest.Id) && !quest.IsRepeatable)
        {
            return QuestRejectReason.AlreadyCompleted;
        }

        if (level < quest.MinLevel)
        {
            return QuestRejectReason.LevelTooLow;
        }

        foreach (var required in quest.RequiredQuests)
        {
            if (!log.IsCompleted(required))
            {
                return QuestRejectReason.MissingPrerequisite;
            }
        }

        return null;
    }

    /// <summary>Regras 4 a 6 de entregar (sem alcance).</summary>
    private static QuestRejectReason? DeliverProblem(QuestData quest, string? npcId, QuestLog log)
    {
        if (!string.Equals(quest.ReceiverNpcId, npcId, StringComparison.Ordinal))
        {
            return QuestRejectReason.WrongNpc;
        }

        if (!log.TryGetProgress(quest.Id, out var progress))
        {
            return QuestRejectReason.NotActive;
        }

        return IsComplete(quest, progress) ? null : QuestRejectReason.ObjectivesIncomplete;
    }
}
