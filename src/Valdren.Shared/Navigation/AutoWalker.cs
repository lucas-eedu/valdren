using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Shared.Navigation;

/// <summary>Resultado de <see cref="AutoWalker.Start"/>.</summary>
public enum AutoWalkStartResult
{
    /// <summary>Caminho achado: a caminhada começou.</summary>
    Started,

    /// <summary>O jogador já está numa área do destino (estado <see cref="AutoWalkState.Arrived"/>).</summary>
    AlreadyThere,

    /// <summary>Nenhuma sequência de zonas leva ao destino.</summary>
    NoRoute,

    /// <summary>Não há caminho na zona até a área da etapa.</summary>
    NoPath,
}

/// <summary>Estado da caminhada automática.</summary>
public enum AutoWalkState
{
    /// <summary>Parada: nunca começou, foi cancelada, travou ou ficou sem caminho.</summary>
    Idle,

    /// <summary>Andando até o destino (inclusive esperando a troca de zona numa saída).</summary>
    Walking,

    /// <summary>Chegou a uma área do destino.</summary>
    Arrived,
}

/// <summary>Acontecimento devolvido junto da direção a mandar.</summary>
public enum AutoWalkEvent
{
    /// <summary>Nada novo.</summary>
    None,

    /// <summary>Acabou de chegar ao destino.</summary>
    Arrived,

    /// <summary>Desistiu depois de <see cref="AutoWalker.MaxRecalculations"/> recálculos sem avanço.</summary>
    Stuck,

    /// <summary>Ficou sem rota ou sem caminho ao recalcular.</summary>
    NoPath,
}

/// <summary>Direção a mandar agora (<c>null</c> é nada a mandar) e o acontecimento.</summary>
/// <param name="Send">Direção do <c>MoveIntent</c>; <c>null</c> quando nada mudou.</param>
/// <param name="Event">Acontecimento novo.</param>
public readonly record struct AutoWalkUpdate(Direction? Send, AutoWalkEvent Event)
{
    /// <summary>Nada a mandar, nada novo.</summary>
    public static AutoWalkUpdate Nothing => new(null, AutoWalkEvent.None);
}

/// <summary>Resultado do início e a direção a mandar.</summary>
/// <param name="Result">Resultado do início.</param>
/// <param name="Send">Direção do primeiro passo; <c>null</c> sem caminhada.</param>
public readonly record struct AutoWalkStart(AutoWalkStartResult Result, Direction? Send);

/// <summary>
/// Máquina da caminhada automática do cliente (ver
/// <c>docs/tecnico/caminhada-automatica.md</c>): diz a direção de cada passo
/// até o destino, por passos normais (<c>MoveIntent</c>) que o servidor valida
/// como os das teclas. Pura e determinística, sem Godot; o relógio vem por
/// parâmetro, em ms.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Com o destino em outra zona, a rota é a de
/// <see cref="ZoneRouteFinder"/>; a área da etapa é a das saídas que levam à
/// próxima zona da rota. Na zona, os tiles de qualquer outra saída são
/// barrados (só a área final de um clique no chão pode ficar sobre uma).</item>
/// <item>Caminho pelo <see cref="TilePathfinder.FindPathToAreas"/>, com limite
/// de expansão da grade inteira (PROVISÓRIO).</item>
/// <item>Ao entrar numa saída da rota, manda <see cref="Direction.None"/>: o
/// servidor troca de zona no fim do passo, e a caminhada recomeça em
/// <see cref="OnZoneEntered"/>.</item>
/// <item>Travamento: sem tile novo por mais que o prazo
/// (<see cref="StuckTimeoutMs"/>), recalcula; depois de
/// <see cref="MaxRecalculations"/> recálculos seguidos sem avanço, desiste.</item>
/// <item>Ao terminar (chegada, travamento, sem caminho ou <see cref="Stop"/>),
/// a intenção devolvida é a direção das teclas recebida por parâmetro (pode
/// ser <see cref="Direction.None"/>), e só se difere da última mandada: com
/// uma tecla segurada, o servidor não segue na direção da caminhada.</item>
/// </list>
/// </remarks>
public sealed class AutoWalker
{
    /// <summary>Prazo mínimo de travamento, em ms. PROVISÓRIO: 1.000.</summary>
    public const int MinStuckTimeoutMs = 1000;

    /// <summary>Fator sobre a duração do último passo no prazo de travamento. PROVISÓRIO: 2.</summary>
    public const int StuckStepFactor = 2;

    /// <summary>Recálculos seguidos sem avanço antes de desistir. PROVISÓRIO: 3.</summary>
    public const int MaxRecalculations = 3;

    private readonly IReadOnlyDictionary<string, IReadOnlyList<ZoneExit>> _exitsByZone;
    private List<(int X, int Y)> _path = new();
    private ZoneGrid? _grid;
    private IReadOnlyList<ZoneExit> _exits = [];
    private string? _nextZone;
    private Direction? _lastSent;
    private long _lastProgressMs;
    private int _lastStepMs;
    private int _recalculations;
    private bool _awaitingZone;

    /// <param name="exitsByZone">Saídas de todas as zonas conhecidas, por id (para a rota entre zonas).</param>
    public AutoWalker(IReadOnlyDictionary<string, IReadOnlyList<ZoneExit>> exitsByZone)
    {
        ArgumentNullException.ThrowIfNull(exitsByZone);
        _exitsByZone = exitsByZone;
    }

    /// <summary>Estado atual.</summary>
    public AutoWalkState State { get; private set; } = AutoWalkState.Idle;

    /// <summary>Se está andando (ou esperando a troca de zona de uma etapa).</summary>
    public bool IsActive => State == AutoWalkState.Walking;

    /// <summary>Destino atual (ou o último, depois da chegada); <c>null</c> parado sem destino.</summary>
    public WalkDestination? Destination { get; private set; }

    /// <summary>Zona em que a caminhada está.</summary>
    public string? ZoneId { get; private set; }

    /// <summary>Tile do jogador visto por último.</summary>
    public (int X, int Y) Tile { get; private set; }

    /// <summary>Áreas da etapa atual nesta zona (as do destino na última etapa, as das saídas nas outras).</summary>
    public IReadOnlyList<TileBounds> StageAreas { get; private set; } = [];

    /// <summary>Se a etapa atual é a última (o destino está nesta zona).</summary>
    public bool IsFinalStage { get; private set; }

    /// <summary>Áreas do destino na zona atual; vazia se o destino está em outra zona.</summary>
    public IReadOnlyList<TileBounds> FinalAreasHere => Destination?.AreasIn(ZoneId) ?? [];

    /// <summary>Tiles que faltam do caminho na zona (o primeiro é o próximo passo).</summary>
    public IReadOnlyList<(int X, int Y)> RemainingPath => _path;

    /// <summary>Na chegada a um destino de NPC: o id do NPC; senão <c>null</c>.</summary>
    public string? ArrivalNpcId { get; private set; }

    /// <summary>Na chegada a um destino de NPC: o tile do ponto <c>npc</c> mais perto; senão <c>null</c>.</summary>
    public (int X, int Y)? ArrivalNpcTile { get; private set; }

    /// <summary>Prazo de travamento atual: o maior entre o mínimo e o fator vezes o último passo.</summary>
    public int StuckTimeoutMs => Math.Max(MinStuckTimeoutMs, StuckStepFactor * _lastStepMs);

    /// <summary>Começa (ou recomeça) a caminhada até o destino.</summary>
    /// <param name="destination">Destino.</param>
    /// <param name="zoneId">Zona atual.</param>
    /// <param name="grid">Grade com colisão da zona atual.</param>
    /// <param name="exits">Saídas da zona atual.</param>
    /// <param name="x">Coluna do jogador.</param>
    /// <param name="y">Linha do jogador.</param>
    /// <param name="nowMs">Relógio, em ms.</param>
    public AutoWalkStart Start(
        WalkDestination destination,
        string zoneId,
        ZoneGrid grid,
        IReadOnlyList<ZoneExit> exits,
        int x,
        int y,
        long nowMs)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(exits);

        Reset();
        Destination = destination;
        EnterZone(zoneId, grid, exits, x, y, nowMs);
        State = AutoWalkState.Walking;

        var result = PlanStage();
        switch (result)
        {
            case AutoWalkStartResult.Started:
                return new AutoWalkStart(result, Emit(NextDirection(), force: true));
            case AutoWalkStartResult.AlreadyThere:
                MarkArrived();
                return new AutoWalkStart(result, null);
            default:
                State = AutoWalkState.Idle;
                return new AutoWalkStart(result, null);
        }
    }

    /// <summary>
    /// Tile novo (ou repetido) do próprio jogador, do <c>EntityMoved</c> ou do
    /// <c>EntitySpawned</c>.
    /// </summary>
    /// <param name="x">Coluna do jogador.</param>
    /// <param name="y">Linha do jogador.</param>
    /// <param name="nowMs">Relógio, em ms.</param>
    /// <param name="stepDurationMs">Duração do passo recebido (0 quando não há).</param>
    /// <param name="manual">Direção das teclas, mandada na chegada ou se a caminhada fica sem caminho.</param>
    public AutoWalkUpdate OnSelfTile(int x, int y, long nowMs, int stepDurationMs = 0, Direction manual = Direction.None)
    {
        if (State != AutoWalkState.Walking)
        {
            return AutoWalkUpdate.Nothing;
        }

        var moved = (x, y) != Tile;
        Tile = (x, y);
        if (moved)
        {
            _lastProgressMs = nowMs;
            _recalculations = 0;
            if (stepDurationMs > 0)
            {
                _lastStepMs = stepDurationMs;
            }
        }

        if (_awaitingZone)
        {
            return AutoWalkUpdate.Nothing;
        }

        if (InStage(x, y))
        {
            return ReachStage(manual);
        }

        var index = _path.IndexOf((x, y));
        if (index >= 0)
        {
            _path.RemoveRange(0, index + 1);
            if (_path.Count > 0)
            {
                return new AutoWalkUpdate(Emit(NextDirection()), AutoWalkEvent.None);
            }
        }
        else if (!moved)
        {
            return AutoWalkUpdate.Nothing;
        }

        // Fora do caminho (um passo a mais por latência): recalcula do tile atual.
        return Replan(force: false, manual);
    }

    /// <summary>
    /// O próprio jogador apareceu na zona nova (depois do <c>ZoneChange</c>
    /// e da tela de carregamento): recalcula a rota e o caminho.
    /// </summary>
    public AutoWalkUpdate OnZoneEntered(
        string zoneId,
        ZoneGrid grid,
        IReadOnlyList<ZoneExit> exits,
        int x,
        int y,
        long nowMs,
        Direction manual = Direction.None)
    {
        ArgumentNullException.ThrowIfNull(zoneId);
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(exits);

        if (State != AutoWalkState.Walking)
        {
            return AutoWalkUpdate.Nothing;
        }

        EnterZone(zoneId, grid, exits, x, y, nowMs);

        // O servidor zera o movimento na troca: a próxima direção sempre sai.
        _lastSent = null;
        return Replan(force: true, manual);
    }

    /// <summary>
    /// Relógio do quadro: sem tile novo por mais que <see cref="StuckTimeoutMs"/>,
    /// recalcula; depois de <see cref="MaxRecalculations"/> recálculos seguidos
    /// sem avanço, desiste (<see cref="AutoWalkEvent.Stuck"/>).
    /// </summary>
    /// <param name="nowMs">Relógio, em ms.</param>
    /// <param name="manual">Direção das teclas, mandada se a caminhada desiste.</param>
    public AutoWalkUpdate Tick(long nowMs, Direction manual = Direction.None)
    {
        if (State != AutoWalkState.Walking || nowMs - _lastProgressMs <= StuckTimeoutMs)
        {
            return AutoWalkUpdate.Nothing;
        }

        _lastProgressMs = nowMs;
        if (_recalculations >= MaxRecalculations)
        {
            var stop = Emit(manual);
            Reset();
            return new AutoWalkUpdate(stop, AutoWalkEvent.Stuck);
        }

        _recalculations++;
        return Replan(force: true, manual);
    }

    /// <summary>Para a caminhada e esquece o destino, sem dizer o que mandar.</summary>
    /// <returns>Se ela estava andando.</returns>
    public bool Cancel()
    {
        var wasActive = IsActive;
        Reset();
        return wasActive;
    }

    /// <summary>
    /// Para a caminhada (dano, morte, diálogo, tecla, novo destino) e devolve
    /// a intenção que devolve o controle às teclas: <paramref name="manual"/>,
    /// a direção das teclas (pode ser <see cref="Direction.None"/>), se ela é
    /// diferente da última que a caminhada mandou; <c>null</c> se já está em
    /// dia ou se a caminhada não estava andando.
    /// </summary>
    /// <param name="manual">Direção atual das teclas (a última enviada por elas).</param>
    public Direction? Stop(Direction manual)
    {
        if (!IsActive)
        {
            Reset();
            return null;
        }

        var send = Emit(manual);
        Reset();
        return send;
    }

    private void Reset()
    {
        State = AutoWalkState.Idle;
        Destination = null;
        ZoneId = null;
        StageAreas = [];
        IsFinalStage = false;
        ArrivalNpcId = null;
        ArrivalNpcTile = null;
        _path = new List<(int X, int Y)>();
        _grid = null;
        _exits = [];
        _nextZone = null;
        _lastSent = null;
        _lastStepMs = 0;
        _recalculations = 0;
        _awaitingZone = false;
    }

    private void EnterZone(string zoneId, ZoneGrid grid, IReadOnlyList<ZoneExit> exits, int x, int y, long nowMs)
    {
        ZoneId = zoneId;
        _grid = grid;
        _exits = exits;
        Tile = (x, y);
        _lastProgressMs = nowMs;
        _recalculations = 0;
        _awaitingZone = false;
        _path = new List<(int X, int Y)>();
    }

    /// <summary>Recalcula a etapa a partir do tile atual e devolve o que mandar.</summary>
    private AutoWalkUpdate Replan(bool force, Direction manual)
    {
        switch (PlanStage())
        {
            case AutoWalkStartResult.Started:
                return new AutoWalkUpdate(Emit(NextDirection(), force), AutoWalkEvent.None);
            case AutoWalkStartResult.AlreadyThere:
                return ReachStage(manual);
            default:
                var stop = Emit(manual);
                Reset();
                return new AutoWalkUpdate(stop, AutoWalkEvent.NoPath);
        }
    }

    /// <summary>
    /// Escolhe a etapa (rota entre zonas e áreas desta zona) e o caminho até
    /// ela a partir de <see cref="Tile"/>.
    /// </summary>
    private AutoWalkStartResult PlanStage()
    {
        var destination = Destination!;
        var grid = _grid!;
        var zoneId = ZoneId!;
        _awaitingZone = false;
        _path = new List<(int X, int Y)>();

        var exitsByZone = new Dictionary<string, IReadOnlyList<ZoneExit>>(StringComparer.Ordinal);
        foreach (var (id, list) in _exitsByZone)
        {
            exitsByZone[id] = list;
        }

        exitsByZone[zoneId] = _exits;

        var route = ZoneRouteFinder.Find(exitsByZone, zoneId, destination.Areas.Keys);
        if (route is null)
        {
            StageAreas = [];
            return AutoWalkStartResult.NoRoute;
        }

        if (route.Count == 1)
        {
            IsFinalStage = true;
            _nextZone = null;
            StageAreas = destination.AreasIn(zoneId);
        }
        else
        {
            IsFinalStage = false;
            _nextZone = route[1];
            StageAreas = ZoneRouteFinder.ExitsTo(_exits, _nextZone);
        }

        if (StageAreas.Count == 0)
        {
            return AutoWalkStartResult.NoRoute;
        }

        var (x, y) = Tile;
        if (InStage(x, y))
        {
            if (IsFinalStage)
            {
                return AutoWalkStartResult.AlreadyThere;
            }

            // Parado dentro da saída da rota: a troca só vale no fim de um
            // passo, então dá um passo (de preferência dentro da mesma saída).
            var step = StepInsideExit(x, y);
            if (step is null)
            {
                return AutoWalkStartResult.NoPath;
            }

            _path.Add(step.Value);
            return AutoWalkStartResult.Started;
        }

        var path = TilePathfinder.FindPathToAreas(
            grid, x, y, StageAreas, CanEnter, Math.Max(1, grid.Width * grid.Height));
        if (path is null || path.Count == 0)
        {
            return AutoWalkStartResult.NoPath;
        }

        _path = path;
        return AutoWalkStartResult.Started;
    }

    /// <summary>
    /// Barra os tiles de qualquer saída que não seja alvo desta etapa (a área
    /// final de um clique no chão pode ficar sobre uma saída).
    /// </summary>
    private bool CanEnter(int x, int y)
    {
        foreach (var exit in _exits)
        {
            if (exit is null || !ZoneRouteFinder.Bounds(exit).Contains(x, y))
            {
                continue;
            }

            if (!IsFinalStage && string.Equals(exit.DestinationZone, _nextZone, StringComparison.Ordinal))
            {
                continue;
            }

            if (IsFinalStage && Destination!.AllowsExitTiles && InStage(x, y))
            {
                continue;
            }

            return false;
        }

        return true;
    }

    /// <summary>Um vizinho passável para pisar de novo na saída: primeiro um dentro dela.</summary>
    private (int X, int Y)? StepInsideExit(int x, int y)
    {
        var grid = _grid!;
        bool Free(int tx, int ty) => !grid.IsBlocked(tx, ty);
        (int X, int Y)? fallback = null;
        foreach (var (dx, dy) in TilePathfinder.Directions)
        {
            if (!TilePathfinder.CanStep(Free, x, y, dx, dy))
            {
                continue;
            }

            if (InStage(x + dx, y + dy))
            {
                return (x + dx, y + dy);
            }

            if (fallback is null && CanEnter(x + dx, y + dy))
            {
                fallback = (x + dx, y + dy);
            }
        }

        return fallback;
    }

    private AutoWalkUpdate ReachStage(Direction manual)
    {
        _path = new List<(int X, int Y)>();
        if (IsFinalStage)
        {
            // Chegou: o controle volta às teclas (None sem tecla segurada).
            var stop = Emit(manual);
            MarkArrived();
            return new AutoWalkUpdate(stop, AutoWalkEvent.Arrived);
        }

        // Na saída da rota: para; o servidor troca de zona no fim do passo.
        _awaitingZone = true;
        return new AutoWalkUpdate(Emit(Direction.None), AutoWalkEvent.None);
    }

    private void MarkArrived()
    {
        State = AutoWalkState.Arrived;
        _path = new List<(int X, int Y)>();
        var destination = Destination;
        if (destination?.NpcId is null
            || ZoneId is null
            || !destination.NpcTiles.TryGetValue(ZoneId, out var tiles)
            || tiles.Count == 0)
        {
            return;
        }

        var (x, y) = Tile;
        var best = tiles[0];
        var bestDistance = TileDistance.Chebyshev(x, y, best.X, best.Y);
        foreach (var tile in tiles)
        {
            var distance = TileDistance.Chebyshev(x, y, tile.X, tile.Y);
            if (distance < bestDistance)
            {
                best = tile;
                bestDistance = distance;
            }
        }

        ArrivalNpcId = destination.NpcId;
        ArrivalNpcTile = best;
    }

    private bool InStage(int x, int y)
    {
        foreach (var area in StageAreas)
        {
            if (area.Contains(x, y))
            {
                return true;
            }
        }

        return false;
    }

    private Direction NextDirection()
    {
        var (x, y) = Tile;
        var (nx, ny) = _path[0];
        return DirectionInput.FromAxes(nx - x, ny - y);
    }

    /// <summary>A direção a mandar, ou <c>null</c> se é a mesma da última (a menos que <paramref name="force"/>).</summary>
    private Direction? Emit(Direction direction, bool force = false)
    {
        if (!force && _lastSent == direction)
        {
            return null;
        }

        _lastSent = direction;
        return direction;
    }
}
