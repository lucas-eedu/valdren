using Valdren.Server.Network;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Leitura do estado de uma entidade da zona, para testes e ferramentas.
/// </summary>
/// <param name="EntityId">Id da entidade, único no servidor.</param>
/// <param name="Name">Nome do personagem.</param>
/// <param name="X">Coluna do tile ocupado.</param>
/// <param name="Y">Fileira do tile ocupado.</param>
/// <param name="Intent">Direção desejada; <see cref="Direction.None"/> é parar.</param>
/// <param name="IsMoving">Se está no meio de um passo.</param>
/// <param name="InCombat">Se está em combate (sempre falso até o marco 3).</param>
public readonly record struct ZoneEntityInfo(
    int EntityId,
    string Name,
    int X,
    int Y,
    Direction Intent,
    bool IsMoving,
    bool InCombat = false);

/// <summary>
/// Pedido de troca de zona: a entidade da sessão terminou um passo dentro do
/// retângulo de uma saída ativa, fora de combate.
/// </summary>
/// <param name="SessionId">Sessão da entidade.</param>
/// <param name="Exit">Saída pisada.</param>
public readonly record struct ZoneExitRequest(long SessionId, ZoneExit Exit);

/// <summary>
/// Zona do servidor: guarda as entidades dos jogadores sobre a grade e aplica
/// o movimento por tile em 8 direções a cada passo do ciclo fixo, avisando as
/// sessões pelo <see cref="ISessionControl"/>.
/// </summary>
/// <remarks>
/// Uso exclusivo da thread do ciclo, sem trava (como o <see cref="HandshakeGate"/>).
/// Jogadores não bloqueiam uns aos outros: só a grade bloqueia. Nada que venha
/// do cliente lança exceção aqui. A zona não troca ninguém de zona: só expõe os
/// pedidos de troca em <see cref="ExitRequests"/>, que o <see cref="GameWorld"/>
/// executa. As saídas começam inativas; quem as ativa é o mundo, depois de
/// conferir o destino.
/// <para>
/// Área de interesse: a zona é dividida em setores de
/// <see cref="ZoneOptions.SectorSize"/> tiles (<see cref="SectorGrid"/>) e
/// cada sessão só recebe <see cref="EntitySpawned"/>, <see cref="EntityMoved"/>
/// e <see cref="EntityDespawned"/> das entidades no próprio setor e nos 8
/// vizinhos. Ao mudar de setor, quem passou a ver a entidade recebe o
/// <see cref="EntitySpawned"/> dela e quem deixou de ver recebe o
/// <see cref="EntityDespawned"/>; a entidade recebe o mesmo das outras.
/// </para>
/// </remarks>
public sealed class Zone
{
    private readonly string _zoneId;
    private readonly ZoneGrid _grid;
    private readonly (int X, int Y)? _entry;
    private readonly IClock _clock;
    private readonly ISessionControl _sessions;
    private readonly EntityIdAllocator _ids;
    private readonly TimeSpan _straightDuration;
    private readonly TimeSpan _diagonalDuration;
    private readonly int _straightDurationMs;
    private readonly int _diagonalDurationMs;
    private readonly ZoneExit[] _exits;
    private readonly bool[] _exitActive;
    private readonly SectorGrid _sectors;

    // Lista para ordem estável de envio e de passo; dicionário para achar pela sessão.
    private readonly List<Entity> _entities = [];
    private readonly Dictionary<long, Entity> _bySession = new();
    private readonly List<ZoneExitRequest> _exitRequests = [];

    /// <summary>Cria a zona com ponto de entrada.</summary>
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
    /// <param name="ids">Alocador de ids compartilhado; sem ele, a zona usa um próprio.</param>
    /// <param name="exits">Saídas da zona (começam inativas); padrão nenhuma.</param>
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
        ZoneOptions? options = null,
        EntityIdAllocator? ids = null,
        IReadOnlyList<ZoneExit>? exits = null)
        : this(zoneId, grid, (entryX, entryY), clock, sessions, options, ids, exits)
    {
    }

    private Zone(
        string zoneId,
        ZoneGrid grid,
        (int X, int Y)? entry,
        IClock clock,
        ISessionControl sessions,
        ZoneOptions? options,
        EntityIdAllocator? ids,
        IReadOnlyList<ZoneExit>? exits)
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

        if (entry is { } e && grid.IsBlocked(e.X, e.Y))
        {
            throw new ArgumentException(
                $"O ponto de entrada ({e.X}, {e.Y}) precisa ser um tile livre dentro da zona.",
                nameof(entry));
        }

        var effective = options ?? new ZoneOptions();
        effective.Validate();

        _zoneId = zoneId;
        _grid = grid;
        _entry = entry;
        _clock = clock;
        _sessions = sessions;
        _ids = ids ?? new EntityIdAllocator();
        _exits = exits?.ToArray() ?? [];
        _exitActive = new bool[_exits.Length];
        _straightDurationMs = effective.StepDurationMs;
        _diagonalDurationMs = effective.DiagonalStepDurationMs;
        _straightDuration = TimeSpan.FromMilliseconds(_straightDurationMs);
        _diagonalDuration = TimeSpan.FromMilliseconds(_diagonalDurationMs);
        _sectors = new SectorGrid(grid.Width, grid.Height, effective.SectorSize);
    }

    /// <summary>
    /// Cria a zona a partir de um mapa lido do Tiled: a grade do mapa é a
    /// colisão, o primeiro ponto <c>entrada</c> (se houver) é o ponto de
    /// entrada e as saídas do mapa ficam guardadas, inativas.
    /// </summary>
    /// <param name="zoneId">Id textual da zona (nome do arquivo sem extensão).</param>
    /// <param name="map">Mapa lido pelo <see cref="TmjZoneReader"/>.</param>
    /// <param name="clock">Relógio do ciclo.</param>
    /// <param name="sessions">Controle das sessões na rede.</param>
    /// <param name="options">Valores do movimento; padrão <see cref="ZoneOptions"/> (provisórios).</param>
    /// <param name="ids">Alocador de ids compartilhado; sem ele, a zona usa um próprio.</param>
    /// <exception cref="ArgumentException">
    /// Id fora do formato, ou ponto de entrada num tile bloqueado.
    /// </exception>
    public static Zone FromMap(
        string zoneId,
        ZoneMap map,
        IClock clock,
        ISessionControl sessions,
        ZoneOptions? options = null,
        EntityIdAllocator? ids = null)
    {
        ArgumentNullException.ThrowIfNull(map);

        var entry = map.Points.FirstOrDefault(p => p.Type == ZonePointType.Entry);
        (int X, int Y)? entryTile = entry is null ? null : (entry.X, entry.Y);

        return new Zone(zoneId, map.Grid, entryTile, clock, sessions, options, ids, map.Exits);
    }

    /// <summary>Id textual da zona (nome do arquivo sem extensão).</summary>
    public string ZoneId => _zoneId;

    /// <summary>Grade de bloqueio da zona.</summary>
    public ZoneGrid Grid => _grid;

    /// <summary>Diz se a zona tem ponto de entrada (só assim aceita <see cref="Join"/>).</summary>
    public bool HasEntry => _entry is not null;

    /// <summary>Lê as coordenadas do ponto de entrada.</summary>
    /// <returns><c>false</c> se a zona não tem ponto de entrada.</returns>
    public bool TryGetEntry(out int x, out int y)
    {
        if (_entry is { } entry)
        {
            (x, y) = entry;
            return true;
        }

        (x, y) = (0, 0);
        return false;
    }

    /// <summary>
    /// Diz se o tile serve para pôr uma entidade parada: dentro da grade e livre.
    /// </summary>
    public bool IsFreeTile(int x, int y) =>
        x >= 0 && y >= 0 && x < _grid.Width && y < _grid.Height && !_grid.IsBlocked(x, y);

    /// <summary>Saídas da zona, na ordem do mapa (ativas ou não).</summary>
    public IReadOnlyList<ZoneExit> Exits => _exits;

    /// <summary>
    /// Pedidos de troca de zona gerados no último <see cref="Step"/>; a lista
    /// é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<ZoneExitRequest> ExitRequests => _exitRequests;

    /// <summary>Quantidade de entidades na zona.</summary>
    public int Count => _entities.Count;

    /// <summary>Diz se a sessão tem uma entidade na zona.</summary>
    public bool HasSession(long sessionId) => _bySession.ContainsKey(sessionId);

    /// <summary>Lado do setor da área de interesse, em tiles.</summary>
    public int SectorSize => _sectors.SectorSize;

    /// <summary>Quantidade de entidades registradas nos setores da zona.</summary>
    public int SectorEntityCount => _sectors.Count;

    /// <summary>Diz se a entidade está registrada em algum setor da zona.</summary>
    public bool IsInSectors(int entityId) => _sectors.Contains(entityId);

    /// <summary>
    /// Diz se a sessão observadora vê a entidade da sessão alvo (setores a no
    /// máximo 1 de distância). Uma sessão sempre vê a si mesma; sessão fora
    /// da zona não vê nem é vista.
    /// </summary>
    public bool IsVisibleTo(long observerSessionId, long targetSessionId)
    {
        if (!_bySession.TryGetValue(observerSessionId, out var observer)
            || !_bySession.TryGetValue(targetSessionId, out var target))
        {
            return false;
        }

        return ReferenceEquals(observer, target) || Sees(observer, target.X, target.Y);
    }

    /// <summary>Diz se a saída da posição indicada está ativa.</summary>
    public bool IsExitActive(int exitIndex) =>
        exitIndex >= 0 && exitIndex < _exitActive.Length && _exitActive[exitIndex];

    /// <summary>
    /// Ativa a saída da posição indicada: terminar um passo dentro dela passa a
    /// gerar pedido de troca. Quem chama já conferiu o destino.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Posição fora da lista de saídas.</exception>
    public void ActivateExit(int exitIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exitIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(exitIndex, _exits.Length);

        _exitActive[exitIndex] = true;
    }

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
                _clock.Elapsed < entity.MoveEndsAt,
                entity.InCombat);
            return true;
        }

        info = default;
        return false;
    }

    /// <summary>
    /// Põe a sessão na zona, no ponto de entrada, parada. Envia à própria sessão
    /// o <see cref="ServerWelcome"/> e depois um <see cref="EntitySpawned"/> para
    /// cada entidade no alcance, incluindo a dela; envia às sessões no alcance o
    /// <see cref="EntitySpawned"/> do novo jogador.
    /// </summary>
    /// <param name="sessionId">Sessão que entra.</param>
    /// <param name="name">Nome do personagem, já aceito pelo handshake.</param>
    /// <returns>
    /// Id da entidade (do alocador, nunca reaproveitado). Se a sessão já está
    /// na zona, nada muda e o id existente é devolvido.
    /// </returns>
    /// <exception cref="InvalidOperationException">A zona não tem ponto de entrada.</exception>
    public int Join(long sessionId, string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_bySession.TryGetValue(sessionId, out var existing))
        {
            return existing.Id;
        }

        if (_entry is not { } entry)
        {
            throw new InvalidOperationException(
                $"A zona '{_zoneId}' não tem ponto de entrada; só se chega nela por uma saída.");
        }

        return JoinAt(sessionId, name, entry.X, entry.Y);
    }

    /// <summary>
    /// Põe a sessão na zona, parada no tile indicado (a posição salva do
    /// personagem). Envia o mesmo que <see cref="Join"/>: à própria sessão o
    /// <see cref="ServerWelcome"/> e depois um <see cref="EntitySpawned"/> para
    /// cada entidade no alcance, incluindo a dela; às sessões no alcance, o
    /// <see cref="EntitySpawned"/> do novo jogador.
    /// </summary>
    /// <returns>
    /// Id da entidade (do alocador). Se a sessão já está na zona, nada muda e
    /// o id existente é devolvido.
    /// </returns>
    /// <exception cref="ArgumentException">Tile bloqueado ou fora da grade.</exception>
    public int JoinAt(long sessionId, string name, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_bySession.TryGetValue(sessionId, out var existing))
        {
            return existing.Id;
        }

        if (!IsFreeTile(x, y))
        {
            throw new ArgumentException(
                $"O tile de entrada ({x}, {y}) precisa ser livre dentro da zona '{_zoneId}'.",
                nameof(x));
        }

        var entity = Add(sessionId, _ids.Next(), name, x, y, inCombat: false);

        // A ordem importa: o welcome primeiro, depois o estado da zona.
        _sessions.TrySend(sessionId, new ServerWelcome(entity.Id, _zoneId));
        AnnounceArrival(entity);

        return entity.Id;
    }

    /// <summary>
    /// Põe na zona, parada no tile indicado, a entidade que veio de outra zona
    /// por uma saída, mantendo id, nome e estado de combate. Envia à própria
    /// sessão o <see cref="ZoneChange"/> e depois um <see cref="EntitySpawned"/>
    /// para cada entidade no alcance, incluindo a dela; envia às sessões no
    /// alcance o <see cref="EntitySpawned"/> do recém-chegado.
    /// </summary>
    /// <exception cref="InvalidOperationException">A sessão já está na zona.</exception>
    /// <exception cref="ArgumentException">Tile bloqueado ou fora da grade.</exception>
    public void Arrive(long sessionId, int entityId, string name, int x, int y, bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(name);

        if (_bySession.ContainsKey(sessionId))
        {
            throw new InvalidOperationException($"A sessão {sessionId} já está na zona '{_zoneId}'.");
        }

        if (_grid.IsBlocked(x, y))
        {
            throw new ArgumentException(
                $"O tile de chegada ({x}, {y}) precisa ser livre dentro da zona '{_zoneId}'.",
                nameof(x));
        }

        var entity = Add(sessionId, entityId, name, x, y, inCombat);

        _sessions.TrySend(sessionId, new ZoneChange(_zoneId, x, y));
        AnnounceArrival(entity);
    }

    /// <summary>
    /// Tira a sessão da zona e dos setores e envia <see cref="EntityDespawned"/>
    /// às sessões que viam a entidade. Sessão que não está na zona: nada acontece.
    /// </summary>
    public void Leave(long sessionId)
    {
        if (!_bySession.Remove(sessionId, out var entity))
        {
            return;
        }

        _entities.Remove(entity);
        _sectors.Remove(entity.Id);

        var despawned = new EntityDespawned(entity.Id);
        foreach (var other in _entities)
        {
            if (Sees(other, entity.X, entity.Y))
            {
                _sessions.TrySend(other.SessionId, despawned);
            }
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
    /// Força o estado "em combate" da entidade da sessão. Por enquanto só os
    /// testes usam: o combate entra no marco 3. Sessão fora da zona: nada muda.
    /// </summary>
    public void SetInCombat(long sessionId, bool value)
    {
        if (_bySession.TryGetValue(sessionId, out var entity))
        {
            entity.InCombat = value;
        }
    }

    /// <summary>
    /// Um passo da zona. Para cada entidade cujo passo em curso acabou, confere
    /// antes se ela parou dentro de uma saída ativa: fora de combate, registra
    /// um pedido de troca em <see cref="ExitRequests"/> e não a move neste
    /// passo. Senão, a entidade com direção desejada e sem passo em curso tenta
    /// andar um tile; movimento aceito ocupa o destino já neste passo e gera
    /// <see cref="EntityMoved"/> para a própria sessão e para as que veem a
    /// entidade antes e depois do passo. Se o passo muda o setor, quem passou a
    /// vê-la recebe o <see cref="EntitySpawned"/> dela no tile de destino, quem
    /// deixou de vê-la recebe o <see cref="EntityDespawned"/>, e ela recebe o
    /// <see cref="EntitySpawned"/> de cada entidade que entrou no alcance e o
    /// <see cref="EntityDespawned"/> de cada uma que saiu.
    /// </summary>
    public void Step()
    {
        var now = _clock.Elapsed;
        _exitRequests.Clear();

        foreach (var entity in _entities)
        {
            if (now < entity.MoveEndsAt)
            {
                continue;
            }

            if (entity.StepPending)
            {
                // O passo terminou agora: a saída só vale no fim do passo.
                entity.StepPending = false;
                if (!entity.InCombat && FindActiveExit(entity.X, entity.Y) is { } exit)
                {
                    _exitRequests.Add(new ZoneExitRequest(entity.SessionId, exit));
                    continue;
                }
            }

            if (!entity.Intent.TryGetOffset(out var dx, out var dy))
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

            var fromX = entity.X;
            var fromY = entity.Y;
            entity.X = targetX;
            entity.Y = targetY;
            entity.MoveEndsAt = now + (diagonal ? _diagonalDuration : _straightDuration);
            entity.StepPending = true;
            var sectorChanged = _sectors.Move(entity.Id, targetX, targetY);

            var moved = new EntityMoved(
                entity.Id,
                targetX,
                targetY,
                diagonal ? _diagonalDurationMs : _straightDurationMs);
            SendStep(entity, fromX, fromY, moved, sectorChanged);
        }
    }

    /// <summary>
    /// Envia as mensagens de um passo aceito, na ordem estável das entidades da zona.
    /// </summary>
    private void SendStep(Entity entity, int fromX, int fromY, EntityMoved moved, bool sectorChanged)
    {
        foreach (var other in _entities)
        {
            if (ReferenceEquals(other, entity))
            {
                _sessions.TrySend(entity.SessionId, moved);
                continue;
            }

            var sawBefore = Sees(other, fromX, fromY);
            var seesAfter = sectorChanged ? Sees(other, entity.X, entity.Y) : sawBefore;

            if (sawBefore && seesAfter)
            {
                _sessions.TrySend(other.SessionId, moved);
            }
            else if (seesAfter)
            {
                _sessions.TrySend(other.SessionId, new EntitySpawned(entity.Id, entity.Name, entity.X, entity.Y));
                _sessions.TrySend(entity.SessionId, new EntitySpawned(other.Id, other.Name, other.X, other.Y));
            }
            else if (sawBefore)
            {
                _sessions.TrySend(other.SessionId, new EntityDespawned(entity.Id));
                _sessions.TrySend(entity.SessionId, new EntityDespawned(other.Id));
            }
        }
    }

    /// <summary>Diz se o observador vê o tile (setores a no máximo 1 de distância).</summary>
    private bool Sees(Entity observer, int x, int y) => _sectors.IsInRange(observer.X, observer.Y, x, y);

    private ZoneExit? FindActiveExit(int x, int y)
    {
        for (var i = 0; i < _exits.Length; i++)
        {
            var exit = _exits[i];
            if (_exitActive[i]
                && x >= exit.X && x < exit.X + exit.Width
                && y >= exit.Y && y < exit.Y + exit.Height)
            {
                return exit;
            }
        }

        return null;
    }

    private Entity Add(long sessionId, int entityId, string name, int x, int y, bool inCombat)
    {
        var entity = new Entity(entityId, sessionId, name, x, y) { InCombat = inCombat };
        _sectors.Add(entityId, x, y);
        _entities.Add(entity);
        _bySession.Add(sessionId, entity);
        return entity;
    }

    /// <summary>
    /// Envia ao recém-chegado um <see cref="EntitySpawned"/> por entidade no
    /// alcance (incluindo a dele) e às sessões no alcance o
    /// <see cref="EntitySpawned"/> dele.
    /// </summary>
    private void AnnounceArrival(Entity entity)
    {
        foreach (var other in _entities)
        {
            if (ReferenceEquals(other, entity) || Sees(entity, other.X, other.Y))
            {
                _sessions.TrySend(entity.SessionId, new EntitySpawned(other.Id, other.Name, other.X, other.Y));
            }
        }

        var spawned = new EntitySpawned(entity.Id, entity.Name, entity.X, entity.Y);
        foreach (var other in _entities)
        {
            if (!ReferenceEquals(other, entity) && Sees(other, entity.X, entity.Y))
            {
                _sessions.TrySend(other.SessionId, spawned);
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

        /// <summary>Há um passo começado cujo fim ainda não foi tratado.</summary>
        public bool StepPending { get; set; }

        /// <summary>Em combate: sempre falso até o marco 3; bloqueia as saídas.</summary>
        public bool InCombat { get; set; }
    }
}
