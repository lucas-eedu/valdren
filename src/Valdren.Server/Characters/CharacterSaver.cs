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
/// <para>
/// Gravação conjunta (<see cref="SubmitTogether"/>, da troca entre
/// jogadores; ver <c>docs/tecnico/personagens.md</c>): o grupo entra na fila
/// de cada membro e descarta a cópia individual que esperava (a mais nova
/// vence). Uma cópia individual que chega antes de o grupo começar troca a
/// parte daquele personagem no grupo, que continua gravado junto; a que
/// chega depois de o grupo começar é gravada depois dele. O grupo só começa
/// quando nenhum membro tem gravação em andamento e grava numa chamada só ao
/// repositório (<see cref="ICharacterRepository.SaveSnapshotsAsync"/>). A
/// falha é tentada de novo até <see cref="GroupAttempts"/> vezes no total,
/// com o grupo na frente da fila dos membros; esgotadas as tentativas, a
/// linha de log sai e a fila segue normal. <see cref="WaitForAsync"/> de
/// qualquer membro e <see cref="FlushAsync"/> esperam o grupo.
/// </para>
/// </remarks>
public sealed class CharacterSaver : ICharacterSnapshotSink
{
    /// <summary>
    /// Tentativas, no total, de uma gravação conjunta que falha. PROVISÓRIO:
    /// ver <c>docs/design/2026-12-04-valores-provisorios-troca.md</c>.
    /// </summary>
    public const int GroupAttempts = 3;

    /// <summary>Espera entre as tentativas da gravação conjunta. PROVISÓRIO.</summary>
    public static readonly TimeSpan DefaultGroupRetryDelay = TimeSpan.FromSeconds(1);

    private readonly ICharacterRepository _repository;
    private readonly TextWriter _log;
    private readonly TimeSpan _groupRetryDelay;
    private readonly object _lock = new();
    private readonly Dictionary<long, Slot> _slots = new();
    private long _saved;
    private long _discarded;
    private long _failed;

    /// <summary>Cria o gravador.</summary>
    /// <param name="repository">Repositório de personagens.</param>
    /// <param name="log">Log das falhas.</param>
    /// <param name="groupRetryDelay">
    /// Espera entre as tentativas da gravação conjunta; padrão
    /// <see cref="DefaultGroupRetryDelay"/> (os testes usam zero).
    /// </param>
    public CharacterSaver(ICharacterRepository repository, TextWriter log, TimeSpan? groupRetryDelay = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(log);

        var delay = groupRetryDelay ?? DefaultGroupRetryDelay;
        ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero, nameof(groupRetryDelay));

        _repository = repository;
        _log = log;
        _groupRetryDelay = delay;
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
                if (slot.Groups.Count > 0)
                {
                    // Há grupo esperando: a cópia nova troca a parte deste
                    // personagem no último grupo, que continua gravado junto.
                    slot.Groups[^1].Parts[snapshot.CharacterId] = snapshot;
                    Interlocked.Increment(ref _discarded);
                    return;
                }

                if (slot.Busy)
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
            }
            else
            {
                slot = new Slot();
                _slots.Add(snapshot.CharacterId, slot);
            }

            StartSingle(snapshot.CharacterId, slot, snapshot);
        }
    }

    /// <inheritdoc />
    /// <exception cref="ArgumentException">Menos de duas cópias, cópia nula ou personagem repetido.</exception>
    public void SubmitTogether(IReadOnlyList<CharacterSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        if (snapshots.Count < 2 || snapshots.Any(s => s is null))
        {
            throw new ArgumentException("A gravação conjunta precisa de pelo menos duas cópias.", nameof(snapshots));
        }

        if (snapshots.Select(s => s.CharacterId).Distinct().Count() != snapshots.Count)
        {
            throw new ArgumentException("A gravação conjunta precisa de personagens diferentes.", nameof(snapshots));
        }

        lock (_lock)
        {
            var group = new Group(snapshots);
            foreach (var id in group.Members)
            {
                if (!_slots.TryGetValue(id, out var slot))
                {
                    slot = new Slot();
                    _slots.Add(id, slot);
                }

                // A cópia individual que esperava perde para a do grupo (mais nova).
                if (slot.Next is not null)
                {
                    slot.Next = null;
                    Interlocked.Increment(ref _discarded);
                }

                slot.Groups.Add(group);
            }

            TryStartGroup(group);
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

    /// <summary>Começa a gravação individual. Chamar com a trava.</summary>
    private void StartSingle(long characterId, Slot slot, CharacterSnapshot snapshot)
    {
        slot.Busy = true;
        _ = Task.Run(async () =>
        {
            await WriteAsync(snapshot);
            Finished([characterId]);
        });
    }

    /// <summary>
    /// Começa o grupo se ele está na frente da fila de todos os membros e
    /// nenhum tem gravação em andamento. Chamar com a trava.
    /// </summary>
    private void TryStartGroup(Group group)
    {
        foreach (var id in group.Members)
        {
            var slot = _slots[id];
            if (slot.Busy || slot.Groups.Count == 0 || !ReferenceEquals(slot.Groups[0], group))
            {
                return;
            }
        }

        foreach (var id in group.Members)
        {
            var slot = _slots[id];
            slot.Busy = true;
            slot.Groups.RemoveAt(0);
        }

        // As partes ficam fixas a partir daqui: o que chegar depois grava depois.
        var parts = group.Members.Select(id => group.Parts[id]).ToArray();
        _ = Task.Run(async () =>
        {
            await WriteGroupAsync(parts);
            Finished(group.Members);
        });
    }

    /// <summary>
    /// Uma gravação (individual ou do grupo) terminou: libera os personagens e
    /// segue a fila de cada um; quem fica sem nada sai da tabela e o
    /// <see cref="Slot.Done"/> completa.
    /// </summary>
    private void Finished(IReadOnlyList<long> characterIds)
    {
        lock (_lock)
        {
            foreach (var id in characterIds)
            {
                _slots[id].Busy = false;
            }

            foreach (var id in characterIds)
            {
                Pump(id);
            }
        }
    }

    /// <summary>Segue a fila do personagem livre. Chamar com a trava.</summary>
    private void Pump(long characterId)
    {
        if (!_slots.TryGetValue(characterId, out var slot) || slot.Busy)
        {
            return;
        }

        if (slot.Next is { } next)
        {
            slot.Next = null;
            StartSingle(characterId, slot, next);
            return;
        }

        if (slot.Groups.Count > 0)
        {
            // Espera os outros membros, se for o caso: o último a ficar livre começa o grupo.
            TryStartGroup(slot.Groups[0]);
            return;
        }

        _slots.Remove(characterId);
        slot.Done.TrySetResult();
    }

    /// <summary>
    /// Grava o grupo numa chamada só ao repositório, com até
    /// <see cref="GroupAttempts"/> tentativas no total.
    /// </summary>
    private async Task WriteGroupAsync(IReadOnlyList<CharacterSnapshot> parts)
    {
        var ids = parts.Select(p => p.CharacterId).Order().ToArray();
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (await _repository.SaveSnapshotsAsync(parts, CancellationToken.None))
                {
                    Interlocked.Add(ref _saved, parts.Count);
                }
                else
                {
                    // Personagem inexistente não melhora com nova tentativa.
                    Interlocked.Increment(ref _failed);
                    await _log.WriteLineAsync($"Troca não gravada: personagens {JoinIds(ids)}: personagem não encontrado.");
                }

                return;
            }
            catch (Exception ex)
            {
                if (attempt >= GroupAttempts)
                {
                    Interlocked.Increment(ref _failed);
                    await _log.WriteLineAsync($"Troca não gravada: personagens {JoinIds(ids)}: {ex.GetType().Name}.");
                    return;
                }
            }

            if (_groupRetryDelay > TimeSpan.Zero)
            {
                await Task.Delay(_groupRetryDelay);
            }
        }
    }

    /// <summary>Ids como "1 e 2" ou "1, 2 e 3".</summary>
    private static string JoinIds(IReadOnlyList<long> ids) =>
        ids.Count == 1
            ? ids[0].ToString(System.Globalization.CultureInfo.InvariantCulture)
            : string.Join(", ", ids.Take(ids.Count - 1)) + " e " + ids[^1];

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

    /// <summary>
    /// Fila de um personagem: se há gravação em andamento, a cópia individual
    /// "próxima" ou os grupos esperando (nunca os dois: a individual que chega
    /// com grupo esperando entra no grupo), e a tarefa que completa quando a
    /// fila esvazia.
    /// </summary>
    private sealed class Slot
    {
        public bool Busy { get; set; }

        public CharacterSnapshot? Next { get; set; }

        public List<Group> Groups { get; } = [];

        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    /// <summary>Gravação conjunta: a parte de cada membro (trocável até o grupo começar).</summary>
    private sealed class Group
    {
        public Group(IReadOnlyList<CharacterSnapshot> snapshots)
        {
            Members = snapshots.Select(s => s.CharacterId).Order().ToArray();
            foreach (var snapshot in snapshots)
            {
                Parts[snapshot.CharacterId] = snapshot;
            }
        }

        public long[] Members { get; }

        public Dictionary<long, CharacterSnapshot> Parts { get; } = new();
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
