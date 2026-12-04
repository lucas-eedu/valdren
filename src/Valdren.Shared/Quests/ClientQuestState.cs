using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Quests;

/// <summary>
/// Espelho, no cliente, das missões ativas do próprio personagem e dos
/// marcadores de missão dos NPCs à vista (ver
/// <c>docs/tecnico/interface-de-missoes.md</c>), montado só com as mensagens do
/// servidor: <see cref="ActiveQuests"/>, <see cref="QuestAccepted"/>,
/// <see cref="QuestProgress"/>, <see cref="QuestCompleted"/>,
/// <see cref="QuestAbandoned"/> e <see cref="NpcQuestMarker"/>. O cliente
/// não deduz marcador: o de cada NPC é sempre o último recebido. Classe pura,
/// sem Godot; as telas só leem daqui.
/// </summary>
public sealed class ClientQuestState
{
    private readonly List<string> _order = new();
    private readonly Dictionary<string, int[]> _progress = new(StringComparer.Ordinal);
    private readonly Dictionary<int, QuestMarker> _markers = new();

    /// <summary>Quantidade de missões ativas.</summary>
    public int Count => _order.Count;

    /// <summary>
    /// As ativas com o progresso (cópias), na ordem de chegada: as do
    /// <see cref="ActiveQuests"/> na ordem recebida e as aceitas depois no fim.
    /// </summary>
    public IReadOnlyList<QuestProgressEntry> Active =>
        _order.Select(id => new QuestProgressEntry(id, _progress[id].ToArray())).ToArray();

    /// <summary>
    /// A missão atual, mostrada embaixo do minimapa (#234): a primeira ativa
    /// na ordem recebida, com o progresso (cópia); <c>null</c> sem missão ativa.
    /// </summary>
    public QuestProgressEntry? Current =>
        _order.Count == 0 ? null : new QuestProgressEntry(_order[0], _progress[_order[0]].ToArray());

    /// <summary>Marcadores guardados, por id da entidade do NPC (só os diferentes de <see cref="QuestMarker.None"/>).</summary>
    public IReadOnlyDictionary<int, QuestMarker> Markers => _markers;

    /// <summary>Se a missão está ativa.</summary>
    public bool IsActive(string? questId) => questId is not null && _progress.ContainsKey(questId);

    /// <summary>Lê o progresso de uma missão ativa (cópia).</summary>
    /// <returns><c>false</c> se a missão não está ativa.</returns>
    public bool TryGetProgress(string? questId, out IReadOnlyList<int> progress)
    {
        if (questId is not null && _progress.TryGetValue(questId, out var values))
        {
            progress = values.ToArray();
            return true;
        }

        progress = [];
        return false;
    }

    /// <summary>Troca todas as missões ativas pelas recebidas, na ordem recebida. Entrada nula é ignorada.</summary>
    public void Apply(ActiveQuests message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _order.Clear();
        _progress.Clear();
        foreach (var quest in message.Quests ?? [])
        {
            if (quest?.QuestId is { } id)
            {
                Put(id, quest.Progress);
            }
        }
    }

    /// <summary>Adiciona a missão aceita no fim, ou substitui o progresso dela se já estava ativa.</summary>
    public void Apply(QuestAccepted message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.QuestId is { } id)
        {
            Put(id, message.Progress);
        }
    }

    /// <summary>Troca o valor de um objetivo.</summary>
    /// <returns><c>false</c> (sem mudar nada) se a missão não está ativa ou o índice não existe.</returns>
    public bool Apply(QuestProgress message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.QuestId is null
            || !_progress.TryGetValue(message.QuestId, out var values)
            || message.ObjectiveIndex < 0
            || message.ObjectiveIndex >= values.Length)
        {
            return false;
        }

        values[message.ObjectiveIndex] = message.Value;
        return true;
    }

    /// <summary>Tira a missão entregue das ativas.</summary>
    /// <returns><c>false</c> se ela não estava ativa.</returns>
    public bool Apply(QuestCompleted message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Remove(message.QuestId);
    }

    /// <summary>Tira a missão abandonada das ativas.</summary>
    /// <returns><c>false</c> se ela não estava ativa.</returns>
    public bool Apply(QuestAbandoned message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return Remove(message.QuestId);
    }

    /// <summary>Guarda o marcador do NPC; <see cref="QuestMarker.None"/> o remove.</summary>
    public void Apply(NpcQuestMarker message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.Marker == QuestMarker.None)
        {
            _markers.Remove(message.NpcEntityId);
        }
        else
        {
            _markers[message.NpcEntityId] = message.Marker;
        }
    }

    /// <summary>O último marcador recebido para a entidade; <see cref="QuestMarker.None"/> sem nenhum.</summary>
    public QuestMarker MarkerFor(int entityId) =>
        _markers.TryGetValue(entityId, out var marker) ? marker : QuestMarker.None;

    /// <summary>Esquece o marcador da entidade (ela saiu da vista).</summary>
    public void ForgetEntity(int entityId) => _markers.Remove(entityId);

    /// <summary>Esquece todos os marcadores (troca de zona).</summary>
    public void ClearMarkers() => _markers.Clear();

    /// <summary>Esquece missões e marcadores (volta ao login).</summary>
    public void Clear()
    {
        _order.Clear();
        _progress.Clear();
        _markers.Clear();
    }

    /// <summary>
    /// Se o <see cref="QuestProgress"/>, aplicado agora, leva o objetivo à
    /// quantidade pedida (estava abaixo dela e chega a ela ou passa). Consultar
    /// antes de aplicar. Missão ativa desconhecida pelos dados, missão não
    /// ativa ou índice fora da lista: <c>false</c>.
    /// </summary>
    public bool CompletesObjective(QuestProgress message, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (data is null
            || message.QuestId is null
            || !_progress.TryGetValue(message.QuestId, out var values)
            || !data.TryGetQuest(message.QuestId, out var quest)
            || message.ObjectiveIndex < 0
            || message.ObjectiveIndex >= values.Length
            || message.ObjectiveIndex >= quest.Objectives.Count)
        {
            return false;
        }

        var count = quest.Objectives[message.ObjectiveIndex].Count;
        return values[message.ObjectiveIndex] < count && message.Value >= count;
    }

    /// <summary>
    /// Se todos os objetivos da missão estão na quantidade pedida, pelo
    /// progresso dado (valor ausente conta como 0).
    /// </summary>
    public static bool AllObjectivesDone(QuestData quest, IReadOnlyList<int> progress)
    {
        ArgumentNullException.ThrowIfNull(quest);
        ArgumentNullException.ThrowIfNull(progress);
        for (var i = 0; i < quest.Objectives.Count; i++)
        {
            var value = i < progress.Count ? progress[i] : 0;
            if (value < quest.Objectives[i].Count)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Ids dos pontos <c>local</c> dos objetivos <c>ir_ate</c> ainda
    /// incompletos das missões ativas, sem repetição, na ordem das missões.
    /// Missão que os dados não conhecem é pulada; sem dados, lista vazia.
    /// </summary>
    public IReadOnlyList<string> ActiveGoToLocalIds(GameData? data)
    {
        var result = new List<string>();
        if (data is null)
        {
            return result;
        }

        foreach (var id in _order)
        {
            if (!data.TryGetQuest(id, out var quest))
            {
                continue;
            }

            var values = _progress[id];
            for (var i = 0; i < quest.Objectives.Count; i++)
            {
                var objective = quest.Objectives[i];
                var value = i < values.Length ? values[i] : 0;
                if (objective.Type == QuestObjectiveType.GoTo
                    && objective.LocalId is { } localId
                    && value < objective.Count
                    && !result.Contains(localId, StringComparer.Ordinal))
                {
                    result.Add(localId);
                }
            }
        }

        return result;
    }

    private void Put(string questId, int[]? progress)
    {
        if (!_progress.ContainsKey(questId))
        {
            _order.Add(questId);
        }

        _progress[questId] = (progress ?? []).ToArray();
    }

    private bool Remove(string? questId)
    {
        if (questId is null || !_progress.Remove(questId))
        {
            return false;
        }

        _order.Remove(questId);
        return true;
    }
}
