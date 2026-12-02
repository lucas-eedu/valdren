namespace Valdren.Server.Characters;

/// <summary>
/// Grava fora do ciclo as cópias (<see cref="CharacterSnapshot"/>) tiradas na
/// thread do ciclo.
/// </summary>
/// <remarks>
/// Por personagem há no máximo uma gravação em andamento e uma única cópia
/// "próxima" guardada: a cópia nova substitui a que ainda não começou (a mais
/// nova vence), e as gravações do mesmo personagem rodam em série, nunca em
/// paralelo. Personagens diferentes gravam em paralelo. Falha de gravação é
/// registrada (só o tipo do erro) e não interrompe a fila do personagem.
/// <see cref="Submit"/> nunca espera o banco; é seguro chamar de qualquer
/// thread.
/// </remarks>
public sealed class CharacterSaver : ICharacterSnapshotSink
{
    private readonly ICharacterRepository _repository;
    private readonly TextWriter _log;
    private readonly object _lock = new();
    private readonly Dictionary<long, Slot> _slots = new();
    private long _saved;
    private long _discarded;
    private long _failed;

    /// <summary>Cria o gravador.</summary>
    public CharacterSaver(ICharacterRepository repository, TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(log);

        _repository = repository;
        _log = log;
    }

    /// <summary>Gravações concluídas com sucesso.</summary>
    public long SavedCount => Interlocked.Read(ref _saved);

    /// <summary>Cópias descartadas porque uma mais nova chegou antes de começarem.</summary>
    public long DiscardedCount => Interlocked.Read(ref _discarded);

    /// <summary>Gravações que falharam.</summary>
    public long FailedCount => Interlocked.Read(ref _failed);

    /// <summary>Personagens com gravação em andamento ou esperando.</summary>
    public int PendingCount
    {
        get
        {
            lock (_lock)
            {
                return _slots.Count;
            }
        }
    }

    /// <inheritdoc />
    public void Submit(CharacterSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        lock (_lock)
        {
            if (_slots.TryGetValue(snapshot.CharacterId, out var slot))
            {
                // Já há gravação em andamento: esta passa a ser a próxima, e a
                // que esperava (se havia) é descartada.
                if (slot.Next is not null)
                {
                    Interlocked.Increment(ref _discarded);
                }

                slot.Next = snapshot;
                return;
            }

            slot = new Slot();
            _slots.Add(snapshot.CharacterId, slot);
            _ = Task.Run(() => RunAsync(snapshot.CharacterId, slot, snapshot));
        }
    }

    /// <summary>
    /// Espera terminar as gravações em andamento e pendentes do personagem (as
    /// entregues até agora). Sem gravação pendente, termina na hora.
    /// </summary>
    public Task WaitForAsync(long characterId, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            return _slots.TryGetValue(characterId, out var slot)
                ? slot.Done.Task.WaitAsync(cancellationToken)
                : Task.CompletedTask;
        }
    }

    /// <summary>
    /// Espera todas as gravações em andamento e pendentes terminarem, até o prazo.
    /// </summary>
    /// <returns>
    /// Quantos personagens ainda tinham gravação pendente quando o prazo acabou
    /// (zero se tudo terminou).
    /// </returns>
    public async Task<int> FlushAsync(TimeSpan timeout)
    {
        Task[] pending;
        lock (_lock)
        {
            pending = _slots.Values.Select(s => s.Done.Task).ToArray();
        }

        if (pending.Length == 0)
        {
            return 0;
        }

        try
        {
            await Task.WhenAll(pending).WaitAsync(timeout);
        }
        catch (TimeoutException)
        {
            // O prazo acabou: devolve quantos ficaram.
        }

        return PendingCount;
    }

    private async Task RunAsync(long characterId, Slot slot, CharacterSnapshot snapshot)
    {
        var current = snapshot;
        while (true)
        {
            await WriteAsync(current);

            lock (_lock)
            {
                if (slot.Next is { } next)
                {
                    slot.Next = null;
                    current = next;
                    continue;
                }

                _slots.Remove(characterId);
            }

            slot.Done.TrySetResult();
            return;
        }
    }

    private async Task WriteAsync(CharacterSnapshot snapshot)
    {
        try
        {
            if (await _repository.SaveSnapshotAsync(snapshot, CancellationToken.None))
            {
                Interlocked.Increment(ref _saved);
            }
            else
            {
                Interlocked.Increment(ref _failed);
                await _log.WriteLineAsync($"Personagem {snapshot.CharacterId} não encontrado ao salvar.");
            }
        }
        catch (Exception ex)
        {
            // Só o tipo do erro: a gravação seguinte do personagem segue normal.
            Interlocked.Increment(ref _failed);
            await _log.WriteLineAsync($"Falha ao salvar o personagem {snapshot.CharacterId}: {ex.GetType().Name}");
        }
    }

    private sealed class Slot
    {
        public CharacterSnapshot? Next { get; set; }

        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

/// <summary>Resultado do salvamento da parada limpa.</summary>
/// <param name="Submitted">Personagens em jogo cuja cópia foi entregue.</param>
/// <param name="Unsaved">Personagens com gravação ainda pendente quando o prazo acabou.</param>
/// <param name="Timeout">Prazo usado.</param>
public sealed record ShutdownSaveResult(int Submitted, int Unsaved, TimeSpan Timeout)
{
    /// <summary>Mensagem para o console.</summary>
    public string Describe() => Unsaved == 0
        ? $"Personagens salvos na parada: {Submitted}."
        : $"Personagens salvos na parada: {Submitted - Math.Min(Unsaved, Submitted)} de {Submitted}; " +
          $"{Unsaved} ficaram sem salvar no prazo de {Timeout.TotalSeconds:0.##} s.";
}

/// <summary>
/// Salvamento da parada limpa: cópia de todos os personagens em jogo e espera
/// das gravações, até o prazo. Chamar só com o ciclo já parado.
/// </summary>
public static class ShutdownSave
{
    /// <summary>
    /// Prazo padrão para as gravações terminarem na parada. PROVISÓRIO (ver
    /// <c>docs/tecnico/personagens.md</c>): dá tempo de gravar dezenas de
    /// personagens sem segurar o Ctrl+C indefinidamente.
    /// </summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Tira a cópia de todos e espera o gravador, até o prazo.</summary>
    public static async Task<ShutdownSaveResult> RunAsync(GameStep step, CharacterSaver saver, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(saver);

        var submitted = step.SnapshotAll();
        var unsaved = await saver.FlushAsync(timeout);
        return new ShutdownSaveResult(submitted, unsaved, timeout);
    }
}
