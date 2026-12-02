using Valdren.Server.Network;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Leitura do estado de uma entidade da zona, para testes e ferramentas.
/// </summary>
/// <param name="EntityId">Id da entidade na zona.</param>
/// <param name="Name">Nome do personagem.</param>
/// <param name="X">Coluna do tile ocupado.</param>
/// <param name="Y">Fileira do tile ocupado.</param>
/// <param name="Intent">Direção desejada; <see cref="Direction.None"/> é parar.</param>
/// <param name="IsMoving">Se está no meio de um passo.</param>
public readonly record struct ZoneEntityInfo(int EntityId, string Name, int X, int Y, Direction Intent, bool IsMoving);

/// <summary>
/// Zona do servidor: guarda as entidades dos jogadores sobre a grade e aplica
/// o movimento por tile em 8 direções a cada passo do ciclo fixo, avisando as
/// sessões pelo <see cref="ISessionControl"/>.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo, sem trava (como o <see cref="HandshakeGate"/>).
/// Jogadores não bloqueiam uns aos outros: só a grade bloqueia. Nada que venha
/// do cliente lança exceção aqui.
/// </remarks>
public sealed class Zone
{
    private readonly string _zoneId;
    private readonly ZoneGrid _grid;
    private readonly int _entryX;
    private readonly int _entryY;
    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly TimeSpan _straightDuration;
    private readonly TimeSpan _diagonalDuration;
    private readonly int _straightDurationMs;
    private readonly int _diagonalDurationMs;

    // Lista para ordem estável de envio e de passo; dicionário para achar pela sessão.
    private readonly List<Entity> _entities = [];
    private readonly Dictionary<long, Entity> _bySession = new();
    private int _nextEntityId = 1;

    /// <summary>Cria a zona.</summary>
    /// <param name="zoneId">
    /// Id textual da zona (nome do arquivo sem extensão, <c>^[a-z0-9-]+$</c>),
    /// enviado no <see cref="ServerWelcome"/>.
    /// </param>
    /// <param name="grid">Grade de bloqueio.</param>
    /// <param name="entryX">Coluna do ponto de entrada (tile livre).</param>
    /// <param name="entryY">Fileira do ponto de entrada (tile livre).</param>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="options">Valores do movimento; padrão <see cref="ZoneOptions"/> (provisórios).</param>
    /// <exception cref="ArgumentException">
    /// Id de zona fora do formato, ou ponto de entrada bloqueado ou fora da grade.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Opções inválidas.</exception>
    public Zone(
        string zoneId,
        ZoneGrid grid,
        int entryX,
        int entryY,
        IClock clock,
        ISessionControl sessions,
        ZoneOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(sessions);

        if (!ZoneAssets.IsValidZoneId(zoneId))
        {
            throw new ArgumentException(
                $"O id da zona '{zoneId}' precisa ter só letras minúsculas sem acento, algarismos e hífen.",
                nameof(zoneId));
        }

        if (grid.IsBlocked(entryX, entryY))
        {
            throw new ArgumentException(
                $"O ponto de entrada ({entryX}, {entryY}) precisa ser um tile livre dentro da zona.",
                nameof(entryX));
        }

        var effective = options ?? new ZoneOptions();
        effective.Validate();

        _zoneId = zoneId;
        _grid = grid;
        _entryX = entryX;
        _entryY = entryY;
        _clock = clock;
        _sessions = sessions;
        _straightDurationMs = effective.StepDurationMs;
        _diagonalDurationMs = effective.DiagonalStepDurationMs;
        _straightDuration = TimeSpan.FromMilliseconds(_straightDurationMs);
        _diagonalDuration = TimeSpan.FromMilliseconds(_diagonalDurationMs);
    }

    /// <summary>
    /// Cria a zona a partir de um mapa lido do Tiled: a grade do mapa é a
    /// colisão e o primeiro ponto <c>entrada</c> é o ponto de entrada.
    /// </summary>
    /// <param name="zoneId">Id textual da zona (nome do arquivo sem extensão).</param>
    /// <param name="map">Mapa lido pelo <see cref="TmjZoneReader"/>.</param>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="options">Valores do movimento; padrão <see cref="ZoneOptions"/> (provisórios).</param>
    /// <exception cref="ArgumentException">
    /// Id fora do formato, mapa sem ponto de entrada, ou entrada bloqueada.
    /// </exception>
    public static Zone FromMap(
        string zoneId,
        ZoneMap map,
        IClock clock,
        ISessionControl sessions,
        ZoneOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(map);

        var entry = map.Points.FirstOrDefault(p => p.Type == ZonePointType.Entry)
            ?? throw new ArgumentException(
                $"O mapa da zona '{zoneId}' não tem ponto de entrada (ponto com 'tipo' igual a 'entrada' na camada 'pontos').",
                nameof(map));

        return new Zone(zoneId, map.Grid, entry.X, entry.Y, clock, sessions, options);
    }

    /// <summary>Id textual da zona (nome do arquivo sem extensão).</summary>
    public string ZoneId => _zoneId;

    /// <summary>Quantidade de entidades na zona.</summary>
    public int Count => _entities.Count;

    /// <summary>Diz se a sessão tem uma entidade na zona.</summary>
    public bool HasSession(long sessionId) => _bySession.ContainsKey(sessionId);

    /// <summary>Lê o estado da entidade da sessão.</summary>
    /// <returns><c>false</c> se a sessão não tem entidade na zona.</returns>
    public bool TryGetEntity(long sessionId, out ZoneEntityInfo info)
    {
        if (_bySession.TryGetValue(sessionId, out var entity))
        {
            info = new ZoneEntityInfo(
                entity.Id,
                entity.Name,
                entity.X,
                entity.Y,
                entity.Intent,
                _clock.Elapsed < entity.MoveEndsAt);
            return true;
        }

        info = default;
        return false;
    }

    /// <summary>
    /// Põe a sessão na zona, no ponto de entrada, parada. Envia à própria sessão
    /// o <see cref="ServerWelcome"/> e depois um <see cref="EntitySpawned"/> para
    /// cada entidade da zona, incluindo a dela; envia às outras sessões o
    /// <see cref="EntitySpawned"/> do novo jogador.
    /// </summary>
    /// <param name="sessionId">Sessão que entra.</param>
    /// <param name="name">Nome do personagem, já aceito pelo handshake.</param>
    /// <returns>
    /// Id da entidade (sequencial a partir de 1, nunca reaproveitado). Se a
    /// sessão já está na zona, nada muda e o id existente é devolvido.
    /// </returns>
    public int Join(long sessionId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_bySession.TryGetValue(sessionId, out var existing))
        {
            return existing.Id;
        }

        var entity = new Entity(_nextEntityId++, sessionId, name, _entryX, _entryY);
        _entities.Add(entity);
        _bySession.Add(sessionId, entity);

        // A ordem importa: o welcome primeiro, depois o estado da zona.
        _sessions.TrySend(sessionId, new ServerWelcome(entity.Id, _zoneId));
        foreach (var other in _entities)
        {
            _sessions.TrySend(sessionId, new EntitySpawned(other.Id, other.Name, other.X, other.Y));
        }

        var spawned = new EntitySpawned(entity.Id, entity.Name, entity.X, entity.Y);
        foreach (var other in _entities)
        {
            if (other.SessionId != sessionId)
            {
                _sessions.TrySend(other.SessionId, spawned);
            }
        }

        return entity.Id;
    }

    /// <summary>
    /// Tira a sessão da zona e envia <see cref="EntityDespawned"/> às outras.
    /// Sessão que não está na zona: nada acontece.
    /// </summary>
    public void Leave(long sessionId)
    {
        if (!_bySession.Remove(sessionId, out var entity))
        {
            return;
        }

        _entities.Remove(entity);

        var despawned = new EntityDespawned(entity.Id);
        foreach (var other in _entities)
        {
            _sessions.TrySend(other.SessionId, despawned);
        }
    }

    /// <summary>
    /// Guarda a direção desejada da entidade da sessão; <see cref="Direction.None"/>
    /// para ao fim do passo em curso. Direção desconhecida ou sessão fora da
    /// zona: ignorada, sem mudar nada.
    /// </summary>
    public void SetIntent(long sessionId, Direction direction)
    {
        if (!direction.IsDefined() || !_bySession.TryGetValue(sessionId, out var entity))
        {
            return;
        }

        entity.Intent = direction;
    }

    /// <summary>
    /// Um passo da zona: cada entidade com direção desejada e sem passo em
    /// curso tenta andar um tile. Movimento aceito ocupa o destino já neste
    /// passo e gera <see cref="EntityMoved"/> para todas as sessões da zona.
    /// </summary>
    public void Step()
    {
        var now = _clock.Elapsed;

        foreach (var entity in _entities)
        {
            if (now < entity.MoveEndsAt || !entity.Intent.TryGetOffset(out var dx, out var dy))
            {
                continue;
            }

            var targetX = entity.X + dx;
            var targetY = entity.Y + dy;
            var diagonal = dx != 0 && dy != 0;

            if (_grid.IsBlocked(targetX, targetY))
            {
                continue;
            }

            // Diagonal não corta quina: os dois vizinhos ortogonais precisam estar livres.
            if (diagonal && (_grid.IsBlocked(entity.X + dx, entity.Y) || _grid.IsBlocked(entity.X, entity.Y + dy)))
            {
                continue;
            }

            entity.X = targetX;
            entity.Y = targetY;
            entity.MoveEndsAt = now + (diagonal ? _diagonalDuration : _straightDuration);

            var moved = new EntityMoved(
                entity.Id,
                targetX,
                targetY,
                diagonal ? _diagonalDurationMs : _straightDurationMs);
            foreach (var receiver in _entities)
            {
                _sessions.TrySend(receiver.SessionId, moved);
            }
        }
    }

    private sealed class Entity(int id, long sessionId, string name, int x, int y)
    {
        public int Id { get; } = id;

        public long SessionId { get; } = sessionId;

        public string Name { get; } = name;

        public int X { get; set; } = x;

        public int Y { get; set; } = y;

        public Direction Intent { get; set; } = Direction.None;

        public TimeSpan MoveEndsAt { get; set; } = TimeSpan.Zero;
    }
}
