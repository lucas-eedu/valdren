namespace Valdren.Shared.Quests;

/// <summary>
/// Progresso salvo de uma missão ativa: o id e o valor de cada objetivo, na
/// ordem de <c>objectives</c>. Igualdade pelo conteúdo.
/// </summary>
/// <param name="QuestId">Id da missão em <c>data/quests.json</c>.</param>
/// <param name="Progress">Valor de cada objetivo (0 até a quantidade pedida).</param>
public sealed record QuestProgressEntry(string QuestId, IReadOnlyList<int> Progress)
{
    /// <summary>Igualdade pelo conteúdo, inclusive o do progresso (em ordem).</summary>
    public bool Equals(QuestProgressEntry? other) =>
        other is not null
        && string.Equals(QuestId, other.QuestId, StringComparison.Ordinal)
        && (Progress ?? []).SequenceEqual(other.Progress ?? []);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(QuestId, StringComparer.Ordinal);
        foreach (var value in Progress ?? [])
        {
            hash.Add(value);
        }

        return hash.ToHashCode();
    }

    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append("QuestId = ").Append(QuestId)
            .Append(", Progress = [").AppendJoin(", ", Progress ?? []).Append(']');
        return true;
    }
}

/// <summary>
/// Estado das missões de um personagem (ver <c>docs/tecnico/missoes.md</c>):
/// as ativas, cada uma com o progresso por objetivo, e o conjunto das
/// concluídas (entregues). Uma missão <c>repetivel</c> pode estar concluída e
/// ativa ao mesmo tempo. Classe pura, sem regra de jogo (as regras ficam em
/// <see cref="QuestRules"/>); no servidor, uso exclusivo da thread do ciclo.
/// </summary>
public sealed class QuestLog
{
    private readonly Dictionary<string, int[]> _active = new(StringComparer.Ordinal);
    private readonly HashSet<string> _completed = new(StringComparer.Ordinal);

    /// <summary>Cria o estado vazio, ou com as missões dadas.</summary>
    /// <param name="active">Missões ativas com o progresso; nulo é nenhuma. Id repetido: vale o último.</param>
    /// <param name="completed">Ids das missões concluídas; nulo é nenhuma.</param>
    public QuestLog(IEnumerable<QuestProgressEntry>? active = null, IEnumerable<string>? completed = null)
    {
        foreach (var entry in active ?? [])
        {
            ArgumentNullException.ThrowIfNull(entry);
            _active[entry.QuestId] = (entry.Progress ?? []).ToArray();
        }

        foreach (var id in completed ?? [])
        {
            ArgumentNullException.ThrowIfNull(id);
            _completed.Add(id);
        }
    }

    /// <summary>Quantidade de missões ativas.</summary>
    public int ActiveCount => _active.Count;

    /// <summary>Ids das missões ativas, em ordem ordinal.</summary>
    public IReadOnlyList<string> ActiveIds => _active.Keys.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Ids das missões concluídas, em ordem ordinal.</summary>
    public IReadOnlyList<string> CompletedIds => _completed.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Se a missão está ativa.</summary>
    public bool IsActive(string? questId) => questId is not null && _active.ContainsKey(questId);

    /// <summary>Se a missão já foi entregue alguma vez.</summary>
    public bool IsCompleted(string? questId) => questId is not null && _completed.Contains(questId);

    /// <summary>Lê o progresso de uma missão ativa (cópia).</summary>
    /// <returns><c>false</c> se a missão não está ativa.</returns>
    public bool TryGetProgress(string? questId, out IReadOnlyList<int> progress)
    {
        if (questId is not null && _active.TryGetValue(questId, out var values))
        {
            progress = values.ToArray();
            return true;
        }

        progress = [];
        return false;
    }

    /// <summary>Põe a missão nas ativas com o progresso dado (substitui o que houver).</summary>
    public void Start(string questId, IReadOnlyList<int> progress)
    {
        ArgumentNullException.ThrowIfNull(questId);
        ArgumentNullException.ThrowIfNull(progress);
        _active[questId] = progress.ToArray();
    }

    /// <summary>Troca o valor de um objetivo de uma missão ativa.</summary>
    /// <returns><c>false</c> se a missão não está ativa, o índice não existe ou o valor não mudou.</returns>
    public bool SetProgress(string questId, int objectiveIndex, int value)
    {
        ArgumentNullException.ThrowIfNull(questId);
        if (!_active.TryGetValue(questId, out var values)
            || objectiveIndex < 0
            || objectiveIndex >= values.Length
            || values[objectiveIndex] == value)
        {
            return false;
        }

        values[objectiveIndex] = value;
        return true;
    }

    /// <summary>Tira a missão das ativas sem concluí-la (abandono); o progresso some.</summary>
    /// <returns><c>false</c> se a missão não estava ativa.</returns>
    public bool Remove(string? questId) => questId is not null && _active.Remove(questId);

    /// <summary>Tira a missão das ativas e a põe nas concluídas (entrega).</summary>
    /// <returns><c>false</c> se a missão não estava ativa (nada muda).</returns>
    public bool Complete(string? questId)
    {
        if (questId is null || !_active.Remove(questId))
        {
            return false;
        }

        _completed.Add(questId);
        return true;
    }

    /// <summary>As ativas com o progresso, em ordem ordinal de id (cópias).</summary>
    public IReadOnlyList<QuestProgressEntry> ActiveEntries() =>
        _active.Keys
            .Order(StringComparer.Ordinal)
            .Select(id => new QuestProgressEntry(id, _active[id].ToArray()))
            .ToArray();
}
