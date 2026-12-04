using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Navigation;
using Valdren.Shared.World;

namespace Valdren.Shared.Hunting;

/// <summary>
/// Máquina do macro de caça do cliente (#232; ver
/// <c>docs/tecnico/macro-de-caca.md</c>): com o jogo aberto, escolhe o alvo,
/// anda até ele, usa as skills e os consumíveis marcados na barra e volta ao
/// ponto de partida, por pedidos normais (<c>MoveIntent</c>,
/// <c>SelectTarget</c>, <c>ClearTarget</c>, <c>UseSkill</c>,
/// <c>UseSkillAtPoint</c> e <c>UseItem</c>) que o servidor valida como os
/// das teclas. Pura e determinística, sem o motor gráfico; o relógio vem no
/// <see cref="HuntInput"/>, em ms.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Liga só vivo, fora de zona segura e com a zona carregada; a área é o
/// quadrado de raio <see cref="HuntSettings.RadiusTiles"/> (Chebyshev) em
/// volta do ponto de partida.</item>
/// <item>Decide no máximo a cada <see cref="DecisionIntervalMs"/>; com diálogo
/// ou carregamento, solta o movimento uma vez (<see cref="Direction.None"/>)
/// e depois não manda nada até a pausa acabar.</item>
/// <item>Por decisão, no máximo um uso de skill ou item, na prioridade: poção
/// de vida, poção de mana, cura, buff e as ofensivas em rotação.</item>
/// <item>O mesmo pedido não sai de novo antes de <see cref="RepeatGuardMs"/>.</item>
/// <item>Alvo: o atual, se vivo e na área; senão o mais perto entre quem
/// atacou nos últimos <see cref="AttackerMemoryMs"/>, depois os outros. Alvo
/// sem caminho fica ignorado por <see cref="UnreachableIgnoreMs"/>.</item>
/// <item>O caminho nunca sai da área nem pisa em saída da zona.</item>
/// <item>Para ao morrer, ao trocar de zona, ao ficar fora da área e pela mão
/// do jogador; na parada devolve a direção das teclas, como o
/// <see cref="AutoWalker.Stop"/>.</item>
/// </list>
/// </remarks>
public sealed class HuntMacro
{
    /// <summary>Intervalo mínimo entre decisões, em ms. PROVISÓRIO: 100.</summary>
    public const int DecisionIntervalMs = 100;

    /// <summary>Tempo antes de repetir o mesmo pedido (mesma skill ou item), em ms. PROVISÓRIO: 600.</summary>
    public const int RepeatGuardMs = 600;

    /// <summary>Memória de quem atacou o jogador, em ms. PROVISÓRIO: 5.000.</summary>
    public const int AttackerMemoryMs = 5000;

    /// <summary>Tempo em que um alvo sem caminho fica ignorado, em ms. PROVISÓRIO: 5.000.</summary>
    public const int UnreachableIgnoreMs = 5000;

    /// <summary>Antecedência para relançar um buff antes de ele acabar, em ms. PROVISÓRIO: 3.000.</summary>
    public const int BuffRefreshMs = 3000;

    private readonly Dictionary<int, long> _attackers = new();
    private readonly Dictionary<int, long> _ignoredUntil = new();
    private readonly Dictionary<string, long> _lastRequestMs = new(StringComparer.Ordinal);
    private IReadOnlyList<ZoneExit> _exits = [];
    private string? _zoneId;
    private Direction? _lastSent;
    private long? _lastDecisionMs;
    private int _rotation;
    private bool _paused;
    private List<(int X, int Y)> _path = new();
    private (int FromX, int FromY, int GoalX, int GoalY, int Radius)? _pathKey;

    /// <summary>Se o macro está ligado.</summary>
    public bool IsActive { get; private set; }

    /// <summary>Ponto de partida (o tile em que foi ligado).</summary>
    public (int X, int Y) Anchor { get; private set; }

    /// <summary>Ajustes em uso (o raio só muda ao ligar de novo).</summary>
    public HuntSettings Settings { get; private set; } = HuntSettings.Default;

    /// <summary>Área de caça: o quadrado do raio em volta do ponto de partida.</summary>
    public TileBounds Area { get; private set; }

    /// <summary>Tiles que faltam do caminho atual (o primeiro é o próximo passo).</summary>
    public IReadOnlyList<(int X, int Y)> RemainingPath => _path;

    /// <summary>
    /// Liga o macro no tile atual. Recusa morto (<see cref="HuntStartResult.Dead"/>),
    /// em zona segura (<see cref="HuntStartResult.SafeZone"/>) ou sem zona
    /// carregada (<see cref="HuntStartResult.NotReady"/>). Ligado de novo,
    /// recomeça do zero no tile atual.
    /// </summary>
    public HuntStartResult Start(HuntSettings settings, HuntInput input)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(input);

        if (!input.Alive)
        {
            return HuntStartResult.Dead;
        }

        if (input.IsSafeZone)
        {
            return HuntStartResult.SafeZone;
        }

        if (input.ZoneId is null || input.Grid is null)
        {
            return HuntStartResult.NotReady;
        }

        Reset();
        Settings = settings.Clamp();
        Anchor = (input.X, input.Y);
        Area = TileBounds.Around(input.X, input.Y, Settings.RadiusTiles);
        _zoneId = input.ZoneId;
        _exits = input.Exits ?? [];
        IsActive = true;
        return HuntStartResult.Started;
    }

    /// <summary>
    /// Troca os ajustes. Ligado, os limiares valem já e o raio fica o do
    /// início até ligar de novo; desligado, troca tudo.
    /// </summary>
    public void ChangeSettings(HuntSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var clamped = settings.Clamp();
        Settings = IsActive ? clamped with { RadiusTiles = Settings.RadiusTiles } : clamped;
    }

    /// <summary>Uma entidade deu dano no próprio jogador: ganha prioridade na escolha do alvo.</summary>
    public void NoteAttacker(int attackerId, long nowMs)
    {
        if (IsActive)
        {
            _attackers[attackerId] = nowMs;
        }
    }

    /// <summary>O próprio jogador morreu: para (<see cref="HuntStopReason.Died"/>).</summary>
    /// <param name="manual">Direção das teclas.</param>
    public HuntUpdate OnSelfDied(Direction manual = Direction.None) => StopWith(HuntStopReason.Died, manual);

    /// <summary>O jogador trocou de zona: para (<see cref="HuntStopReason.LeftZone"/>).</summary>
    /// <param name="manual">Direção das teclas.</param>
    public HuntUpdate OnZoneChanged(Direction manual = Direction.None) => StopWith(HuntStopReason.LeftZone, manual);

    /// <summary>
    /// Para pela mão do jogador (<see cref="HuntStopReason.Manual"/>) e
    /// devolve a direção das teclas, se ela difere da última mandada pelo
    /// macro. Desligado, não devolve nada.
    /// </summary>
    /// <param name="manual">Direção das teclas.</param>
    public HuntUpdate Stop(Direction manual = Direction.None) => StopWith(HuntStopReason.Manual, manual);

    /// <summary>Desliga sem mandar nada (volta ao login, queda da conexão).</summary>
    /// <returns>Se ele estava ligado.</returns>
    public bool Cancel()
    {
        var wasActive = IsActive;
        Reset();
        return wasActive;
    }

    /// <summary>
    /// Relógio do quadro: decide (no máximo a cada <see cref="DecisionIntervalMs"/>)
    /// o alvo, o passo e o uso de skill ou item, e devolve os pedidos a mandar.
    /// </summary>
    /// <param name="input">Retrato do momento.</param>
    /// <param name="manual">Direção das teclas, mandada se o macro parar.</param>
    public HuntUpdate Tick(HuntInput input, Direction manual = Direction.None)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (!IsActive)
        {
            return HuntUpdate.Nothing;
        }

        if (input.Paused)
        {
            return EnterPause();
        }

        _paused = false;
        if (!input.Alive)
        {
            return StopWith(HuntStopReason.Died, manual);
        }

        if (!string.Equals(input.ZoneId, _zoneId, StringComparison.Ordinal))
        {
            return StopWith(HuntStopReason.LeftZone, manual);
        }

        if (input.Grid is not { } grid)
        {
            return HuntUpdate.Nothing;
        }

        var now = input.NowMs;
        if (_lastDecisionMs is { } last && now - last < DecisionIntervalMs)
        {
            return HuntUpdate.Nothing;
        }

        _lastDecisionMs = now;
        if (!Area.Contains(input.X, input.Y))
        {
            return StopWith(HuntStopReason.OutOfArea, manual);
        }

        _exits = input.Exits ?? [];
        Forget(now);

        var commands = new List<HuntCommand>();
        var marks = Marks(input.Bar);
        var offensives = marks.Where(m => m.Skill is { IsOffensive: true }).Select(m => m.Skill!).ToList();

        var target = ChooseTarget(input, commands);
        if (target is { } chosen)
        {
            if (!MoveToTarget(input, grid, chosen, AttackDistance(input, offensives), commands))
            {
                target = null;
            }
        }
        else
        {
            ReturnToAnchor(input, grid, commands);
        }

        PickUse(input, grid, marks, offensives, target, commands);
        return new HuntUpdate(commands, null);
    }

    /// <summary>
    /// Com diálogo ou carregamento: na primeira decisão da pausa solta o
    /// movimento (o servidor guarda a direção) e esquece o caminho; nas
    /// seguintes, nada. O macro continua ligado e retoma ao sair da pausa.
    /// </summary>
    private HuntUpdate EnterPause()
    {
        if (_paused)
        {
            return HuntUpdate.Nothing;
        }

        _paused = true;
        ClearPath();
        var send = Emit(Direction.None);
        return send is { } direction ? new HuntUpdate([HuntCommand.Move(direction)], null) : HuntUpdate.Nothing;
    }

    private HuntUpdate StopWith(HuntStopReason reason, Direction manual)
    {
        if (!IsActive)
        {
            return HuntUpdate.Nothing;
        }

        var send = Emit(manual);
        Reset();
        return new HuntUpdate(send is { } direction ? [HuntCommand.Move(direction)] : [], reason);
    }

    private void Reset()
    {
        IsActive = false;
        Anchor = default;
        Area = default;
        _attackers.Clear();
        _ignoredUntil.Clear();
        _lastRequestMs.Clear();
        _exits = [];
        _zoneId = null;
        _lastSent = null;
        _lastDecisionMs = null;
        _rotation = 0;
        _path = new List<(int X, int Y)>();
        _pathKey = null;
        _paused = false;
    }

    /// <summary>Esquece quem atacou há mais de <see cref="AttackerMemoryMs"/> e os alvos ignorados vencidos.</summary>
    private void Forget(long now)
    {
        foreach (var (id, at) in _attackers.ToArray())
        {
            if (now - at > AttackerMemoryMs)
            {
                _attackers.Remove(id);
            }
        }

        foreach (var (id, until) in _ignoredUntil.ToArray())
        {
            if (until <= now)
            {
                _ignoredUntil.Remove(id);
            }
        }
    }

    /// <summary>Os espaços marcados com uso automático, na ordem da barra (0 a 23).</summary>
    private static List<(SkillData? Skill, ItemData? Item)> Marks(ClientActionBar? bar)
    {
        var marks = new List<(SkillData? Skill, ItemData? Item)>();
        if (bar is null)
        {
            return marks;
        }

        for (var slot = 0; slot < ActionBar.ActionBar.SlotCount; slot++)
        {
            if (!bar.SlotAt(slot).AutoUse)
            {
                continue;
            }

            if (bar.SkillAt(slot) is { } skill)
            {
                marks.Add((skill, null));
            }
            else if (bar.ItemAt(slot) is { Consumable: not null } item)
            {
                marks.Add((null, item));
            }
        }

        return marks;
    }

    /// <summary>
    /// Mantém o alvo atual se ele é um monstro vivo na área (e não ignorado);
    /// senão escolhe o melhor (manda <c>SelectTarget</c>) ou, sem nenhum,
    /// limpa o alvo que sobrou (manda <c>ClearTarget</c>).
    /// </summary>
    private HuntMonster? ChooseTarget(HuntInput input, List<HuntCommand> commands)
    {
        var now = input.NowMs;
        var candidates = new List<HuntMonster>();
        foreach (var monster in input.Monsters ?? [])
        {
            if (Area.Contains(monster.X, monster.Y) && !IsIgnored(monster.EntityId, now))
            {
                candidates.Add(monster);
            }
        }

        if (input.TargetId is { } current)
        {
            foreach (var monster in candidates)
            {
                if (monster.EntityId == current)
                {
                    return monster;
                }
            }
        }

        var best = Nearest(input.X, input.Y, candidates.Where(m => _attackers.ContainsKey(m.EntityId)))
            ?? Nearest(input.X, input.Y, candidates);
        if (best is { } chosen)
        {
            commands.Add(HuntCommand.Select(chosen.EntityId));
            return chosen;
        }

        if (input.TargetId is not null)
        {
            commands.Add(HuntCommand.Clear());
        }

        return null;
    }

    /// <summary>O mais perto por Chebyshev, desempate pela distância euclidiana ao quadrado e pelo menor id.</summary>
    private static HuntMonster? Nearest(int x, int y, IEnumerable<HuntMonster> monsters)
    {
        HuntMonster? best = null;
        var bestChebyshev = int.MaxValue;
        var bestSquared = long.MaxValue;
        foreach (var monster in monsters)
        {
            var chebyshev = TileDistance.Chebyshev(x, y, monster.X, monster.Y);
            var dx = (long)monster.X - x;
            var dy = (long)monster.Y - y;
            var squared = (dx * dx) + (dy * dy);
            if (best is null
                || chebyshev < bestChebyshev
                || (chebyshev == bestChebyshev && squared < bestSquared)
                || (chebyshev == bestChebyshev && squared == bestSquared && monster.EntityId < best.Value.EntityId))
            {
                best = monster;
                bestChebyshev = chebyshev;
                bestSquared = squared;
            }
        }

        return best;
    }

    private bool IsIgnored(int entityId, long now) =>
        _ignoredUntil.TryGetValue(entityId, out var until) && until > now;

    /// <summary>O menor entre o alcance do ataque básico (pelo menos 1) e o menor alcance &gt; 0 das ofensivas marcadas.</summary>
    private static int AttackDistance(HuntInput input, IReadOnlyList<SkillData> offensives)
    {
        var distance = Math.Max(1, input.AttackRangeTiles);
        foreach (var skill in offensives)
        {
            if (skill.RangeTiles > 0)
            {
                distance = Math.Min(distance, skill.RangeTiles);
            }
        }

        return distance;
    }

    /// <summary>
    /// No alcance e com visão: para (<see cref="Direction.None"/>). Senão,
    /// anda pelo caminho até a distância de ataque (sem visão, até o lado do
    /// alvo). Sem caminho, o alvo fica ignorado e o jogador para.
    /// </summary>
    /// <returns>Se o alvo é alcançável.</returns>
    private bool MoveToTarget(HuntInput input, ZoneGrid grid, HuntMonster target, int distance, List<HuntCommand> commands)
    {
        var (x, y) = (input.X, input.Y);
        var sight = LineOfSight.HasLineOfSight(grid, x, y, target.X, target.Y);
        if (TileDistance.Chebyshev(x, y, target.X, target.Y) <= distance && sight)
        {
            ClearPath();
            EmitMove(Direction.None, commands);
            return true;
        }

        var radius = sight ? distance : 1;
        var path = PathTo(grid, x, y, target.X, target.Y, radius);
        if (path is null || path.Count == 0)
        {
            _ignoredUntil[target.EntityId] = input.NowMs + UnreachableIgnoreMs;
            ClearPath();
            EmitMove(Direction.None, commands);
            return false;
        }

        EmitMove(DirectionInput.FromAxes(path[0].X - x, path[0].Y - y), commands);
        return true;
    }

    /// <summary>Sem alvo: volta ao ponto de partida; nele, para uma vez e espera.</summary>
    private void ReturnToAnchor(HuntInput input, ZoneGrid grid, List<HuntCommand> commands)
    {
        var (x, y) = (input.X, input.Y);
        if ((x, y) == Anchor)
        {
            ClearPath();
            EmitMove(Direction.None, commands);
            return;
        }

        var path = PathTo(grid, x, y, Anchor.X, Anchor.Y, 0);
        if (path is null || path.Count == 0)
        {
            ClearPath();
            EmitMove(Direction.None, commands);
            return;
        }

        EmitMove(DirectionInput.FromAxes(path[0].X - x, path[0].Y - y), commands);
    }

    /// <summary>Caminho até o quadrado de raio dado em volta do tile; refeito só quando a partida ou o objetivo mudam.</summary>
    private List<(int X, int Y)>? PathTo(ZoneGrid grid, int x, int y, int goalX, int goalY, int radius)
    {
        var key = (x, y, goalX, goalY, radius);
        if (_pathKey == key)
        {
            return _path;
        }

        var side = (2 * Settings.RadiusTiles) + 1;
        var path = TilePathfinder.FindPathToAreas(
            grid, x, y, [TileBounds.Around(goalX, goalY, radius)], CanEnter, Math.Max(1, side * side));
        if (path is null)
        {
            ClearPath();
            return null;
        }

        _path = path;
        _pathKey = key;
        return path;
    }

    private void ClearPath()
    {
        _path = new List<(int X, int Y)>();
        _pathKey = null;
    }

    /// <summary>Só os tiles dentro da área e fora de qualquer saída da zona.</summary>
    private bool CanEnter(int x, int y)
    {
        if (!Area.Contains(x, y))
        {
            return false;
        }

        foreach (var exit in _exits)
        {
            if (exit is not null && ZoneRouteFinder.Bounds(exit).Contains(x, y))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// No máximo um uso por decisão, na prioridade: poção de vida, poção de
    /// mana, cura, buff e a próxima ofensiva da rotação (só com alvo).
    /// </summary>
    private void PickUse(
        HuntInput input,
        ZoneGrid grid,
        IReadOnlyList<(SkillData? Skill, ItemData? Item)> marks,
        IReadOnlyList<SkillData> offensives,
        HuntMonster? target,
        List<HuntCommand> commands)
    {
        if (input.Bar is not { } bar)
        {
            return;
        }

        var now = input.NowMs;
        var hpLow = Below(input.CurrentHp, input.MaxHp, Settings.HpThresholdPercent);
        var mpLow = Below(input.CurrentMp, input.MaxMp, Settings.MpThresholdPercent);

        if (hpLow && TryUseItem(input, bar, marks, c => c.RestoreHp > 0, commands))
        {
            return;
        }

        if (mpLow && TryUseItem(input, bar, marks, c => c.RestoreMp > 0, commands))
        {
            return;
        }

        if (hpLow)
        {
            foreach (var (skill, _) in marks)
            {
                if (skill is not null && IsHeal(skill) && CanUseSkill(input, bar, skill))
                {
                    UseSkill(skill, HuntCommand.Skill(skill.Id, input.SelfId), now, commands);
                    return;
                }
            }
        }

        foreach (var (skill, _) in marks)
        {
            if (skill is not null && IsBuff(skill) && NeedsBuff(input, skill) && CanUseSkill(input, bar, skill))
            {
                UseSkill(skill, HuntCommand.Skill(skill.Id, input.SelfId), now, commands);
                return;
            }
        }

        if (target is not { } t || offensives.Count == 0)
        {
            return;
        }

        var count = offensives.Count;
        var start = _rotation % count;
        for (var k = 0; k < count; k++)
        {
            var index = (start + k) % count;
            var skill = offensives[index];
            if (!InSkillRange(grid, input, skill, t) || !CanUseSkill(input, bar, skill))
            {
                continue;
            }

            var command = skill.TargetType == SkillTargetType.GroundArea
                ? HuntCommand.SkillAt(skill.Id, t.X, t.Y)
                : HuntCommand.Skill(skill.Id, t.EntityId);
            UseSkill(skill, command, now, commands);
            _rotation = (index + 1) % count;
            return;
        }
    }

    private bool TryUseItem(
        HuntInput input,
        ClientActionBar bar,
        IReadOnlyList<(SkillData? Skill, ItemData? Item)> marks,
        Func<ConsumableData, bool> kind,
        List<HuntCommand> commands)
    {
        foreach (var (_, item) in marks)
        {
            if (item?.Consumable is not { } consumable || !kind(consumable))
            {
                continue;
            }

            var key = "i:" + item.Id;
            if ((input.ItemCount?.Invoke(item.Id) ?? 0) <= 0
                || bar.RemainingItemCooldownMs(item.Id, input.NowMs) > 0
                || Repeated(key, input.NowMs))
            {
                continue;
            }

            _lastRequestMs[key] = input.NowMs;
            commands.Add(HuntCommand.Item(item.Id));
            return true;
        }

        return false;
    }

    private void UseSkill(SkillData skill, HuntCommand command, long now, List<HuntCommand> commands)
    {
        _lastRequestMs["s:" + skill.Id] = now;
        commands.Add(command);
    }

    private bool CanUseSkill(HuntInput input, ClientActionBar bar, SkillData skill) =>
        bar.IsLearned(skill.Id)
        && bar.RemainingCooldownMs(skill.Id, input.NowMs) == 0
        && !ClientActionBar.LacksMana(skill, input.CurrentMp)
        && !Repeated("s:" + skill.Id, input.NowMs);

    private bool Repeated(string key, long now) =>
        _lastRequestMs.TryGetValue(key, out var at) && now - at < RepeatGuardMs;

    /// <summary>Se a vida (ou mana) está abaixo da porcentagem; nunca com máxima 0 ou limiar 0.</summary>
    private static bool Below(int current, int max, int percent) =>
        max > 0 && (long)current * 100 < (long)percent * max;

    private static bool IsSupport(SkillData skill) => skill.TargetType is SkillTargetType.Self or SkillTargetType.Ally;

    private static bool IsHeal(SkillData skill) =>
        IsSupport(skill)
        && skill.Effects.Any(e => e.Type == SkillEffectType.Heal)
        && !skill.Effects.Any(e => e.Type == SkillEffectType.Buff);

    private static bool IsBuff(SkillData skill) =>
        IsSupport(skill) && skill.Effects.Any(e => e.Type == SkillEffectType.Buff);

    /// <summary>O buff falta ou algum efeito dele acaba em menos de <see cref="BuffRefreshMs"/>.</summary>
    private static bool NeedsBuff(HuntInput input, SkillData skill)
    {
        var active = (input.Effects?.Active(input.NowMs) ?? [])
            .Where(e => string.Equals(e.SkillId, skill.Id, StringComparison.Ordinal))
            .ToList();
        return active.Count == 0 || active.Min(e => e.RemainingMs(input.NowMs)) < BuffRefreshMs;
    }

    /// <summary>Alvo (ou o tile dele) no alcance da skill e com visão.</summary>
    private static bool InSkillRange(ZoneGrid grid, HuntInput input, SkillData skill, HuntMonster target) =>
        TileDistance.Chebyshev(input.X, input.Y, target.X, target.Y) <= skill.RangeTiles
        && LineOfSight.HasLineOfSight(grid, input.X, input.Y, target.X, target.Y);

    private void EmitMove(Direction direction, List<HuntCommand> commands)
    {
        if (Emit(direction) is { } send)
        {
            commands.Add(HuntCommand.Move(send));
        }
    }

    /// <summary>A direção a mandar, ou <c>null</c> se é a mesma da última mandada.</summary>
    private Direction? Emit(Direction direction)
    {
        if (_lastSent == direction)
        {
            return null;
        }

        _lastSent = direction;
        return direction;
    }
}
