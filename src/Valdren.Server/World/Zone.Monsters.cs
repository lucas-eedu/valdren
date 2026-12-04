using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Economy;
using Valdren.Shared.Messages;
using Valdren.Shared.Parties;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Server.World;

/// <summary>
/// Leitura do estado de um monstro de ponto, para testes e ferramentas.
/// </summary>
/// <param name="EntityId">Id da entidade.</param>
/// <param name="MonsterId">Id do monstro em <c>data/monsters.json</c>.</param>
/// <param name="Level">Nível.</param>
/// <param name="State">Estado da IA.</param>
/// <param name="SpawnX">Coluna do ponto de origem.</param>
/// <param name="SpawnY">Fileira do ponto de origem.</param>
/// <param name="X">Coluna do tile ocupado.</param>
/// <param name="Y">Fileira do tile ocupado.</param>
/// <param name="TargetId">Jogador perseguido ou de quem foge; <c>null</c> sem alvo.</param>
/// <param name="CurrentHp">Vida atual.</param>
/// <param name="MaxHp">Vida máxima.</param>
/// <param name="IsActive">Se algum jogador da zona vê o tile (só assim a IA roda).</param>
/// <param name="IsSummon">Se é ajudante chamado por um chefe (ver <c>docs/tecnico/chefes.md</c>).</param>
/// <param name="SummonerId">Id da entidade do chefe que chamou o ajudante; <c>null</c> fora de ajudante.</param>
public readonly record struct MonsterInfo(
    int EntityId,
    string MonsterId,
    int Level,
    MonsterState State,
    int SpawnX,
    int SpawnY,
    int X,
    int Y,
    int? TargetId,
    int CurrentHp,
    int MaxHp,
    bool IsActive,
    bool IsSummon = false,
    int? SummonerId = null);

/// <summary>
/// Monstros de ponto da zona: surgimento, IA (vagar, perceber, perseguir,
/// fugir, voltar), ataque contra jogadores, morte e reaparecimento (ver
/// <c>docs/tecnico/monstros.md</c>).
/// </summary>
public sealed partial class Zone
{
    private readonly List<MonsterSpawnPoint> _spawnPoints = [];
    private readonly List<long> _damagedSessions = [];
    private readonly List<MonsterKill> _kills = [];
    private readonly List<long> _deaths = [];

    /// <summary>
    /// Sessões cujo jogador levou dano de monstro no último <see cref="Step"/>,
    /// sem repetição, na ordem do primeiro golpe; a lista é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> DamagedSessions => _damagedSessions;

    /// <summary>
    /// Abates de monstros de ponto no último <see cref="Step"/> que têm quem
    /// receba a experiência, na ordem das mortes; a lista é refeita a cada passo.
    /// </summary>
    public IReadOnlyList<MonsterKill> Kills => _kills;

    /// <summary>
    /// Sessões cujo jogador morreu por dano de monstro ou de outro jogador
    /// (PvP) no último <see cref="Step"/>, na ordem das mortes; a lista é
    /// refeita a cada passo.
    /// </summary>
    public IReadOnlyList<long> Deaths => _deaths;

    /// <summary>Pontos de monstro da zona, na ordem do mapa.</summary>
    public IReadOnlyList<MonsterSpawnPoint> SpawnPoints => _spawnPoints;

    /// <summary>Ids dos monstros de ponto vivos na zona, na ordem das entidades.</summary>
    public IReadOnlyList<int> MonsterIds => _entities.Where(e => e.Brain is not null).Select(e => e.Id).ToArray();

    /// <summary>Lê o estado de um monstro de ponto.</summary>
    /// <returns><c>false</c> se não há monstro de ponto vivo com esse id na zona.</returns>
    public bool TryGetMonster(int entityId, out MonsterInfo info)
    {
        if (_byId.TryGetValue(entityId, out var entity) && entity.Brain is { } brain && entity.Vitals is { } vitals)
        {
            info = new MonsterInfo(
                entity.Id,
                brain.Point.Monster.Id,
                entity.Level,
                brain.State,
                brain.Point.X,
                brain.Point.Y,
                entity.X,
                entity.Y,
                entity.TargetId,
                vitals.CurrentHp,
                vitals.MaxHp,
                IsActive(entity),
                brain.IsSummon,
                brain.SummonerId);
            return true;
        }

        info = default;
        return false;
    }

    /// <summary>
    /// Resolve os pontos <c>monstro</c> do mapa contra os dados do jogo, sem
    /// criar nada: confere dados presentes, zona não segura, id existente,
    /// nível na faixa, tile livre fora de saída e, para monstro com tamanho de
    /// grupo, <c>quantidade</c> dentro dele; resolve as skills do monstro.
    /// </summary>
    /// <exception cref="ArgumentException">Algum ponto inválido; a mensagem cita a zona, o tile e o id.</exception>
    private static List<MonsterSpawnPoint> ResolveMonsterPoints(string zoneId, ZoneMap map, GameData? gameData)
    {
        var resolved = new List<MonsterSpawnPoint>();
        foreach (var point in map.Points)
        {
            if (point.Type != ZonePointType.Monster)
            {
                continue;
            }

            var where = $"O ponto de monstro '{point.Id}' no tile ({point.X}, {point.Y}) da zona '{zoneId}'";
            if (gameData is null)
            {
                throw new ArgumentException(
                    $"{where} precisa dos dados do jogo (data/monsters.json), que não foram passados.", nameof(gameData));
            }

            if (map.IsSafe)
            {
                throw new ArgumentException(
                    $"{where} está numa zona segura; monstros não entram em zona segura.", nameof(map));
            }

            if (!gameData.TryGetMonster(point.Id, out var monster))
            {
                throw new ArgumentException(
                    $"{where} usa um id que não existe em data/monsters.json.", nameof(map));
            }

            var level = point.Level ?? monster.MinLevel;
            if (level < monster.MinLevel || level > monster.MaxLevel)
            {
                throw new ArgumentException(
                    $"{where} tem nível {level}, fora da faixa do monstro ({monster.MinLevel} a {monster.MaxLevel}).",
                    nameof(map));
            }

            if (map.Grid.IsBlocked(point.X, point.Y))
            {
                throw new ArgumentException($"{where} está num tile bloqueado.", nameof(map));
            }

            if (map.Exits.Any(e => IsInside(e, point.X, point.Y)))
            {
                throw new ArgumentException(
                    $"{where} está dentro de uma saída; monstros não pisam em saída.", nameof(map));
            }

            if (monster is { MinGroupSize: { } minGroup, MaxGroupSize: { } maxGroup }
                && (point.Quantity < minGroup || point.Quantity > maxGroup))
            {
                throw new ArgumentException(
                    $"{where} tem quantidade {point.Quantity}, fora do tamanho de grupo do monstro ({minGroup} a {maxGroup}).",
                    nameof(map));
            }

            resolved.Add(new MonsterSpawnPoint(
                point.X, point.Y, monster, level, point.Quantity, point.Radius, ResolveMonsterSkills(where, monster, gameData)));
        }

        return resolved;
    }

    /// <summary>
    /// As skills do monstro resolvidas nos dados, na ordem da lista. A carga
    /// já confere que existem e são de monstro; dados montados à mão que
    /// fujam disso viram erro de montagem da zona.
    /// </summary>
    private static SkillData[] ResolveMonsterSkills(string where, MonsterData monster, GameData gameData)
    {
        var skills = new SkillData[monster.SkillIds.Count];
        for (var i = 0; i < skills.Length; i++)
        {
            var id = monster.SkillIds[i];
            if (!gameData.TryGetSkill(id, out var skill) || !skill.IsMonsterSkill)
            {
                throw new ArgumentException(
                    $"{where} usa o monstro '{monster.Id}', cuja skill '{id}' não existe em data/skills.json ou não é skill de monstro (sem classId).",
                    nameof(gameData));
            }

            skills[i] = skill;
        }

        return skills;
    }

    private static bool IsInside(ZoneExit exit, int x, int y) =>
        x >= exit.X && x < exit.X + exit.Width && y >= exit.Y && y < exit.Y + exit.Height;

    /// <summary>Registra o ponto e faz surgir os monstros dele.</summary>
    private void AddSpawnPoint(MonsterSpawnPoint point)
    {
        _spawnPoints.Add(point);
        var now = _clock.Elapsed;
        for (var i = 0; i < point.Quantity; i++)
        {
            SpawnMonster(point, now);
        }
    }

    /// <summary>
    /// Diz se o tile serve a um monstro: dentro da grade, livre e fora de
    /// qualquer saída (ativa ou não). Monstros não usam saídas.
    /// </summary>
    private bool IsMonsterTile(int x, int y)
    {
        if (_grid.IsBlocked(x, y))
        {
            return false;
        }

        foreach (var exit in _exits)
        {
            if (IsInside(exit, x, y))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Um monstro novo (id novo do alocador) num tile sorteado do ponto, com
    /// vida cheia, vagando; quem vê o tile recebe o <see cref="EntitySpawned"/>.
    /// Chefe (<c>boss</c>) ganha a luta (<see cref="Bosses.BossFight"/>) com as
    /// fases dos dados e o comportamento registrado, se houver.
    /// </summary>
    private void SpawnMonster(MonsterSpawnPoint point, TimeSpan now)
    {
        if (!point.TryPickTile(IsMonsterTile, _behaviorRandom, out var tile))
        {
            // Não acontece: o próprio ponto é validado como livre e fora de saída.
            return;
        }

        var stats = point.Monster.StatsAt(point.Level);
        var brain = new MonsterBrain(point) { NextWanderAt = now + MonsterAi.WanderPause(_aiOptions, _behaviorRandom) };
        if (point.Monster.Boss)
        {
            brain.Boss = new Bosses.BossFight(point.Monster.Phases);
            brain.Behavior = Bosses.BossBehaviors.TryGet(point.Monster.Id, out var behavior) ? behavior : null;
        }

        var entity = new Entity(_ids.Next(), sessionId: 0, hasSession: false, point.Monster.Name, EntityKind.Monster, point.Level, tile.X, tile.Y)
        {
            BaseStats = stats,
            Stats = stats,
            Vitals = Vitals.FromStats(stats),
            Attack = point.Monster.BasicAttack,
            Brain = brain,
        };
        Register(entity);
        point.AddMember(entity.Id);
        AnnounceArrival(entity);
    }

    /// <summary>Fase 2 do passo: reaparecimentos vencidos (correm mesmo sem jogador).</summary>
    private void ProcessRespawns(TimeSpan now)
    {
        foreach (var point in _spawnPoints)
        {
            var due = point.TakeDueRespawns(now);
            for (var i = 0; i < due; i++)
            {
                SpawnMonster(point, now);
            }
        }
    }

    /// <summary>
    /// Monstro ativo: o tile dele está nos setores vizinhos de pelo menos um
    /// jogador da zona (a mesma regra da área de interesse).
    /// </summary>
    private bool IsActive(Entity monster)
    {
        foreach (var other in _entities)
        {
            if (other.HasSession && Sees(other, monster.X, monster.Y))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Fase 3 do passo: IA dos monstros ativos que não estão no meio de um
    /// passo, na ordem das entidades.
    /// </summary>
    private void RunMonsterAi(TimeSpan now)
    {
        foreach (var monster in _entities)
        {
            if (monster.Brain is not { } brain || now < monster.MoveEndsAt || !IsActive(monster))
            {
                continue;
            }

            switch (brain.State)
            {
                case MonsterState.Wander:
                    WanderTick(monster, brain, now);
                    break;
                case MonsterState.Chase:
                    ChaseTick(monster, brain, now);
                    break;
                case MonsterState.Flee:
                    FleeTick(monster, brain, now);
                    break;
                case MonsterState.Return:
                    ReturnTick(monster, brain, now);
                    break;
            }
        }

        FlushSummonDespawns();
    }

    private void WanderTick(Entity monster, MonsterBrain brain, TimeSpan now)
    {
        var data = brain.Point.Monster;
        if (data.Behavior == MonsterBehavior.Aggressive && FindPerceived(monster, data.PerceptionRadiusTiles) is { } seen)
        {
            Provoke(monster, seen, now);
            ChaseTick(monster, brain, now);
            return;
        }

        if (now < brain.NextWanderAt)
        {
            return;
        }

        brain.NextWanderAt = now + MonsterAi.WanderPause(_aiOptions, _behaviorRandom);
        var step = MonsterAi.ChooseWanderStep(
            IsMonsterTile,
            monster.X,
            monster.Y,
            brain.Point.X,
            brain.Point.Y,
            brain.Point.Radius + _aiOptions.WanderExtraRadiusTiles,
            _behaviorRandom);
        if (step is { } s)
        {
            MoveMonster(monster, s.Dx, s.Dy, now);
        }
    }

    /// <summary>
    /// Jogador vivo mais próximo (Chebyshev; empate pela ordem das entidades)
    /// a no máximo o raio e com linha de visão; <c>null</c> se nenhum.
    /// </summary>
    private Entity? FindPerceived(Entity monster, int radius)
    {
        if (radius <= 0)
        {
            return null;
        }

        Entity? best = null;
        var bestDistance = int.MaxValue;
        foreach (var other in _entities)
        {
            if (!IsLivingPlayer(other))
            {
                continue;
            }

            var distance = TileDistance.Chebyshev(monster.X, monster.Y, other.X, other.Y);
            if (distance > radius || distance >= bestDistance
                || !LineOfSight.HasLineOfSight(_grid, monster.X, monster.Y, other.X, other.Y))
            {
                continue;
            }

            best = other;
            bestDistance = distance;
        }

        return best;
    }

    /// <summary>
    /// O monstro de ponto foi golpeado ou percebeu um jogador. Vagando: entra
    /// em combate contra ele (passivo foge, defensivo e agressivo perseguem) e
    /// os outros membros vivos do mesmo ponto que estão vagando entram junto,
    /// mesmo inativos. Perseguindo ou fugindo: mantém o alvo. Voltando: nada.
    /// </summary>
    private void Provoke(Entity monster, Entity player, TimeSpan now)
    {
        var brain = monster.Brain!;
        if (brain.State == MonsterState.Return)
        {
            return;
        }

        brain.LastAttackerId = player.Id;
        if (brain.State != MonsterState.Wander)
        {
            return;
        }

        EnterCombat(monster, player, now);
        foreach (var memberId in brain.Point.Members)
        {
            if (memberId != monster.Id
                && _byId.TryGetValue(memberId, out var member)
                && member.Brain is { State: MonsterState.Wander })
            {
                EnterCombat(member, player, now);
            }
        }
    }

    private static void EnterCombat(Entity monster, Entity player, TimeSpan now)
    {
        monster.Brain!.State = MonsterAi.ReactionOf(monster.Brain.Point.Monster.Behavior);
        monster.TargetId = player.Id;
        monster.LastCombatAt = now;
    }

    private void ChaseTick(Entity monster, MonsterBrain brain, TimeSpan now)
    {
        var data = brain.Point.Monster;
        if (!TryGetLivingPlayer(monster.TargetId, out var target)
            || TileDistance.Chebyshev(monster.X, monster.Y, brain.Point.X, brain.Point.Y) > data.ChaseRadiusTiles)
        {
            BeginReturn(monster, brain, now);
            return;
        }

        if (CanHit(monster, target))
        {
            // No alcance e à vista: fica parado; o ataque sai na fase dos ataques.
            return;
        }

        var path = TilePathfinder.FindPath(
            _grid, monster.X, monster.Y, target.X, target.Y, IsMonsterTile, PathBox(brain), _aiOptions.PathMaxExpandedNodes);
        if (path is not { Count: > 0 })
        {
            BeginReturn(monster, brain, now);
            return;
        }

        MoveMonster(monster, path[0].X - monster.X, path[0].Y - monster.Y, now);
    }

    private void FleeTick(Entity monster, MonsterBrain brain, TimeSpan now)
    {
        if (!IsInCombat(monster, now) || !TryGetLivingPlayer(monster.TargetId, out var threat))
        {
            BeginReturn(monster, brain, now);
            return;
        }

        var step = MonsterAi.ChooseFleeStep(
            IsMonsterTile,
            monster.X,
            monster.Y,
            threat.X,
            threat.Y,
            brain.Point.X,
            brain.Point.Y,
            brain.Point.Monster.ChaseRadiusTiles);
        if (step is { } s)
        {
            MoveMonster(monster, s.Dx, s.Dy, now);
        }
    }

    private void BeginReturn(Entity monster, MonsterBrain brain, TimeSpan now)
    {
        brain.State = MonsterState.Return;
        monster.TargetId = null;
        ReturnTick(monster, brain, now);
    }

    private void ReturnTick(Entity monster, MonsterBrain brain, TimeSpan now)
    {
        if (brain.IsSummon)
        {
            // PROVISÓRIO: ajudante de chefe não volta, some (docs/design/2026-12-02-valores-provisorios-chefes.md).
            SendSummonAway(monster);
            return;
        }

        var point = brain.Point;
        if (monster.X == point.X && monster.Y == point.Y)
        {
            ArriveHome(monster, brain, now);
            return;
        }

        var path = TilePathfinder.FindPath(
            _grid, monster.X, monster.Y, point.X, point.Y, IsMonsterTile, PathBox(brain), _aiOptions.PathMaxExpandedNodes);
        if (path is not { Count: > 0 })
        {
            TeleportHome(monster, brain, now);
            return;
        }

        MoveMonster(monster, path[0].X - monster.X, path[0].Y - monster.Y, now);
    }

    /// <summary>
    /// Chegou ao ponto (ou foi teleportado a ele): sem efeitos de skill, vida
    /// cheia, sem alvo, fora de combate, tabela de dano zerada, volta a vagar.
    /// Chefe: a luta reinicia (fases de novo disponíveis, skill de área pronta)
    /// e os ajudantes chamados vivos somem (ver <see cref="ResetBossFight"/>).
    /// </summary>
    private void ArriveHome(Entity monster, MonsterBrain brain, TimeSpan now)
    {
        ResetBossFight(brain);
        ClearEffects(monster, notify: true);
        monster.Vitals?.RestoreFull();
        monster.TargetId = null;
        monster.LastCombatAt = null;
        brain.LastAttackerId = null;
        brain.ClearDamage();
        brain.State = MonsterState.Wander;
        brain.NextWanderAt = now + MonsterAi.WanderPause(_aiOptions, _behaviorRandom);
    }

    /// <summary>
    /// Sem caminho até o ponto (não deve acontecer nos mapas atuais): some de
    /// onde está e reaparece no tile do ponto, com o mesmo id e vida cheia.
    /// </summary>
    private void TeleportHome(Entity monster, MonsterBrain brain, TimeSpan now)
    {
        var despawned = new EntityDespawned(monster.Id);
        foreach (var other in _entities)
        {
            if (other.HasSession && Sees(other, monster.X, monster.Y))
            {
                Send(other, despawned);
            }
        }

        monster.X = brain.Point.X;
        monster.Y = brain.Point.Y;
        monster.MoveEndsAt = now;
        _sectors.Move(monster.Id, monster.X, monster.Y);
        ArriveHome(monster, brain, now);

        var spawned = SpawnedOf(monster);
        foreach (var other in _entities)
        {
            if (other.HasSession && Sees(other, monster.X, monster.Y))
            {
                Send(other, spawned);
            }
        }
    }

    /// <summary>
    /// Um passo de monstro por tile em 8 direções, com a duração efetiva dele
    /// (a de <c>data/monsters.json</c> com os efeitos de passo ativos, como a
    /// lentidão; diagonal = passo × fator da diagonal, arredondado); as
    /// mensagens seguem o passo do jogador (<see cref="SendStep"/>).
    /// </summary>
    private void MoveMonster(Entity monster, int dx, int dy, TimeSpan now)
    {
        var baseStepMs = monster.Brain!.Point.Monster.StepDurationMs;
        var stepMs = HasStepModifier(monster) ? EffectiveStepMs(monster, baseStepMs) : baseStepMs;
        var diagonal = dx != 0 && dy != 0;
        var durationMs = diagonal ? (int)Math.Round(stepMs * _diagonalFactor) : stepMs;

        var fromX = monster.X;
        var fromY = monster.Y;
        monster.X += dx;
        monster.Y += dy;
        monster.MoveEndsAt = now + TimeSpan.FromMilliseconds(durationMs);
        var sectorChanged = _sectors.Move(monster.Id, monster.X, monster.Y);
        SendStep(monster, fromX, fromY, new EntityMoved(monster.Id, monster.X, monster.Y, durationMs), sectorChanged);
    }

    private TileBounds PathBox(MonsterBrain brain) =>
        TileBounds.Around(brain.Point.X, brain.Point.Y, brain.Point.Monster.ChaseRadiusTiles + _aiOptions.PathBoxMarginTiles);

    /// <summary>Alvo no alcance do ataque do monstro (Chebyshev) e com linha de visão.</summary>
    private bool CanHit(Entity monster, Entity target) =>
        monster.Stats is { } stats
        && TileDistance.Chebyshev(monster.X, monster.Y, target.X, target.Y) <= stats.AttackRangeTiles
        && LineOfSight.HasLineOfSight(_grid, monster.X, monster.Y, target.X, target.Y);

    private static bool IsLivingPlayer(Entity entity) =>
        entity.HasSession && entity.Stats is not null && entity.Vitals is { IsDead: false };

    private bool TryGetLivingPlayer(int? entityId, out Entity player)
    {
        if (entityId is { } id && _byId.TryGetValue(id, out var found) && IsLivingPlayer(found))
        {
            player = found;
            return true;
        }

        player = null!;
        return false;
    }

    /// <summary>
    /// Fase 5 do passo: a vez de atacar do monstro de ponto, se vale: está
    /// perseguindo e vivo, o alvo é um jogador vivo com perfil e o intervalo
    /// passou. Primeiro a skill (ver <see cref="TryMonsterSkill"/>); usou, a
    /// vez acabou. Senão, o ataque básico, se o alvo está no alcance
    /// (Chebyshev) e há linha de visão. Dano pela mesma fórmula do jogador; o
    /// jogador entra em combate. Se a vida do jogador chega a 0, ele morre
    /// neste passo (ver <see cref="KillPlayer"/>).
    /// </summary>
    private void TryMonsterAttack(Entity monster, TimeSpan now)
    {
        if (monster.Brain is not { State: MonsterState.Chase } brain
            || monster.Stats is not { } stats
            || monster.Vitals is not { IsDead: false } monsterVitals
            || monster.Attack is not { } attackType
            || now < monster.NextAttackAt
            || !TryGetLivingPlayer(monster.TargetId, out var target)
            || target.Stats is not { } targetStats
            || target.Vitals is not { } targetVitals)
        {
            return;
        }

        if (TryMonsterSkill(monster, brain, monsterVitals, target, now))
        {
            // PROVISÓRIO: a skill ocupa a vez do ataque básico (docs/design/2026-12-02-valores-provisorios-monstros.md).
            monster.NextAttackAt = now + TimeSpan.FromMilliseconds(stats.AttackIntervalMs);
            return;
        }

        if (!CanHit(monster, target))
        {
            return;
        }

        var damage = DamageCalculator.Compute(attackType, stats, targetStats, _random);
        targetVitals.TakeDamage(damage);
        monster.NextAttackAt = now + TimeSpan.FromMilliseconds(stats.AttackIntervalMs);
        monster.LastCombatAt = now;
        target.LastCombatAt = now;

        SendDamage(monster, target, new EntityDamaged(monster.Id, target.Id, damage, HpPermille(targetVitals)));
        if (!_damagedSessions.Contains(target.SessionId))
        {
            _damagedSessions.Add(target.SessionId);
        }

        if (targetVitals.IsDead)
        {
            KillPlayer(target);
        }
    }

    /// <summary>
    /// Morte do jogador por dano de monstro: a intenção de movimento vira
    /// <see cref="Direction.None"/>, o alvo dele é limpo, o diálogo aberto
    /// fecha (com <see cref="DialogClosed"/>), todo monstro de ponto
    /// que o perseguia ou fugia dele passa a voltar ao ponto sem alvo (sem se
    /// mover neste passo), quem vê o tile recebe o <see cref="EntityDied"/>
    /// (inclusive ele) e a sessão entra em <see cref="Deaths"/>. Exceções dos
    /// chefes (ver <c>docs/tecnico/chefes.md</c>): chefe cujo comportamento
    /// escolhe outro alvo (o Arauto, pelo dano) segue perseguindo o novo
    /// alvo; ajudante chamado não volta, some. Morte por jogador (com
    /// <paramref name="killer"/>): o status de PvP da vítima é lido antes de
    /// limpar a marcação dela, e o karma do matador sobe pelas regras de
    /// <c>docs/tecnico/pvp.md</c> (ver <see cref="ApplyPvpKill"/>). Em toda
    /// morte a marcação da vítima some e, se o status mudou, quem a vê recebe
    /// o <see cref="EntityPvpStatus"/>.
    /// </summary>
    /// <param name="player">Jogador que morreu.</param>
    /// <param name="killer">Jogador que deu o golpe que zerou a vida; <c>null</c> na morte por monstro.</param>
    private void KillPlayer(Entity player, Entity? killer = null)
    {
        var victimStatus = player.Pvp.StatusAt(_clock.Elapsed);
        player.Pvp.FlaggedUntil = null;
        player.ForcedTargetId = null;
        player.Intent = Direction.None;
        player.TargetId = null;
        ClearEffects(player, notify: true);
        CloseDialog(player);

        foreach (var other in _entities)
        {
            if (other.Brain is { State: MonsterState.Chase or MonsterState.Flee } brain && other.TargetId == player.Id)
            {
                if (brain.IsSummon)
                {
                    SendSummonAway(other);
                    continue;
                }

                if (brain is { State: MonsterState.Chase, Behavior: { } behavior }
                    && behavior.ChooseTargetAfterDeath(brain.Damage, IsLivingPlayerId) is { } next)
                {
                    other.TargetId = next;
                    continue;
                }

                brain.State = MonsterState.Return;
                brain.LastAttackerId = null;
                other.TargetId = null;
            }
        }

        SendToViewers(player, new EntityDied(player.Id));
        _deaths.Add(player.SessionId);
        UpdatePvpStatus(player, _clock.Elapsed);
        if (killer is not null)
        {
            ApplyPvpKill(killer, victimStatus);
        }
    }

    /// <summary>
    /// Quem recebe a experiência do monstro: o jogador vivo, ainda na zona,
    /// com mais dano efetivo na tabela; empate, quem golpeou primeiro.
    /// </summary>
    private Entity? FindKillRecipient(MonsterBrain brain)
    {
        Entity? best = null;
        var bestDamage = 0L;
        foreach (var (playerId, damage) in brain.Damage)
        {
            if (damage > bestDamage && TryGetLivingPlayer(playerId, out var player))
            {
                best = player;
                bestDamage = damage;
            }
        }

        return best;
    }

    /// <summary>
    /// Elegíveis para dividir o abate (ver <c>docs/tecnico/grupo.md</c>):
    /// quem recebe, sempre primeiro, seguido dos outros membros do grupo dele,
    /// na ordem do grupo, que estão nesta zona, vivos e a até
    /// <see cref="PartyRules.ShareRangeTiles"/> (Chebyshev) do tile do monstro.
    /// Sem grupo (ou sem consulta de grupos), só quem recebe.
    /// </summary>
    private List<Entity> FindKillSharers(Entity recipient, Entity monster)
    {
        var eligible = new List<Entity> { recipient };
        if (_parties is null)
        {
            return eligible;
        }

        foreach (var sessionId in _parties.MembersOf(recipient.SessionId))
        {
            if (sessionId != recipient.SessionId
                && _bySession.TryGetValue(sessionId, out var member)
                && IsLivingPlayer(member)
                && TileDistance.Chebyshev(monster.X, monster.Y, member.X, member.Y) <= PartyRules.ShareRangeTiles)
            {
                eligible.Add(member);
            }
        }

        return eligible;
    }

    /// <summary>
    /// Fase 6 do passo: monstro de ponto com vida 0 sai da zona e dos
    /// setores, quem o via recebe o <see cref="EntityDespawned"/>, quem o
    /// tinha como alvo fica sem alvo, e o reaparecimento fica marcado para
    /// agora + <c>respawnMs</c>. Antes de sair, o abate entra em
    /// <see cref="Kills"/> com quem recebe a experiência (ver
    /// <see cref="FindKillRecipient"/>); sem ninguém que sirva, não entra. Em
    /// grupo, entra um abate por elegível (ver <see cref="FindKillSharers"/>),
    /// cada um com a parte de <see cref="PartyRules.ShareBaseExperience"/>.
    /// Cada elegível, na mesma ordem, também avança as missões (<c>derrotar</c>
    /// e, em monstro que não é chefe, as quedas de item, ver
    /// <c>docs/tecnico/missoes.md</c>). O <c>chefe</c> de um chefe avança
    /// antes, uma vez por jogador, para todos da tabela de dano dele ainda na
    /// zona e para os elegíveis (ver <see cref="BossCreditOf"/>), e cada um
    /// deles sorteia logo depois as quedas de item de missão do chefe
    /// (decisão do dono, #132); de monstro que não é chefe, o <c>chefe</c>
    /// avança junto com o <c>derrotar</c>. Com <see cref="ZoneOptions.GoldPerMonsterLevel"/>
    /// maior que 0, cada elegível recebe ainda, logo depois das missões dele,
    /// a parte de ouro (<c>EconomyRules.GoldShare</c>) pelo <see cref="DeliverLoot"/>,
    /// e depois sorteia os <c>drops</c> do monstro (ver <see cref="RollMonsterDrops"/>).
    /// A experiência em grupo soma o bônus de grupo da zona (<see cref="PartyBonus"/>).
    /// Ajudante chamado por chefe sai sem abate, sem ouro, sem
    /// missão e sem reaparecimento; chefe que morre leva junto os ajudantes
    /// vivos (somem, ver <c>docs/tecnico/chefes.md</c>).
    /// </summary>
    private void RemoveDeadMonsters(TimeSpan now)
    {
        var dead = _entities.Where(e => e.Brain is not null && e.Vitals is { IsDead: true }).ToArray();
        foreach (var monster in dead)
        {
            var data = monster.Brain!.Point.Monster;
            var eligible = !monster.Brain.IsSummon && FindKillRecipient(monster.Brain) is { } recipient
                ? FindKillSharers(recipient, monster)
                : [];
            if (eligible.Count > 0)
            {
                var share = PartyRules.ShareBaseExperience(
                    data.ExperienceAt(monster.Level), eligible.Count, _partyBonus.ExperiencePercent);
                foreach (var member in eligible)
                {
                    _kills.Add(new MonsterKill(
                        member.SessionId,
                        member.Id,
                        monster.Id,
                        data.Id,
                        monster.Level,
                        share,
                        eligible.Count));
                }
            }

            // Missões: o chefe de chefe primeiro, com a queda de item de missão
            // (todos da tabela e os elegíveis, uma vez cada; #132).
            if (data.Boss && !monster.Brain.IsSummon)
            {
                foreach (var player in BossCreditOf(monster.Brain, eligible))
                {
                    OnBossCredited(player, data, monster.X, monster.Y);
                }
            }

            // Depois derrotar e, em monstro que não é chefe, queda de item, para cada
            // elegível, na mesma ordem; logo depois das missões, o ouro dele
            // (ZoneOptions.GoldPerMonsterLevel; 0 = desligado), pelo ponto único do loot;
            // por último, os drops do monstro (#239), com o bônus de loot da zona em grupo.
            var gold = EconomyRules.GoldShare(monster.Level, eligible.Count, _goldPerMonsterLevel);
            foreach (var member in eligible)
            {
                OnMonsterKilled(member, data, monster.X, monster.Y);
                if (gold > 0)
                {
                    DeliverLoot(member, EconomyRules.GoldItemId, gold, monster.X, monster.Y);
                }

                RollMonsterDrops(member, data, eligible.Count, monster.X, monster.Y);
            }

            // Sai da zona: os efeitos somem sem mensagem (quem o via recebe o EntityDespawned).
            ClearEffects(monster, notify: false);
            _entities.Remove(monster);
            _byId.Remove(monster.Id);
            _sectors.Remove(monster.Id);

            var brain = monster.Brain!;
            brain.State = MonsterState.Dead;
            brain.Point.MemberDied(monster.Id, now + TimeSpan.FromMilliseconds(brain.Point.Monster.RespawnMs));
            OnBossOrHelperDied(monster, brain);

            var despawned = new EntityDespawned(monster.Id);
            foreach (var other in _entities)
            {
                if (other.TargetId == monster.Id)
                {
                    other.TargetId = null;
                }

                if (other.HasSession && Sees(other, monster.X, monster.Y))
                {
                    Send(other, despawned);
                }
            }
        }

        FlushSummonDespawns();
    }

    /// <summary>Estado da IA de um monstro de ponto.</summary>
    private sealed class MonsterBrain(MonsterSpawnPoint point)
    {
        /// <summary>Ponto de origem.</summary>
        public MonsterSpawnPoint Point { get; } = point;

        public MonsterState State { get; set; } = MonsterState.Wander;

        /// <summary>Luta de chefe; só monstro com <c>boss</c> tem.</summary>
        public Bosses.BossFight? Boss { get; set; }

        /// <summary>Comportamento de chefe registrado para o monstro; nulo usa só as fases dos dados.</summary>
        public Bosses.IBossBehavior? Behavior { get; set; }

        /// <summary>Se é ajudante chamado por um chefe.</summary>
        public bool IsSummon { get; init; }

        /// <summary>Id da entidade do chefe que chamou o ajudante.</summary>
        public int? SummonerId { get; init; }

        /// <summary>Instante do próximo passo de vagar.</summary>
        public TimeSpan NextWanderAt { get; set; }

        /// <summary>Quem o golpeou ou foi percebido por último.</summary>
        public int? LastAttackerId { get; set; }

        private readonly List<(int PlayerId, long Damage)> _damage = [];

        /// <summary>
        /// Dano efetivo somado por jogador (id da entidade), na ordem do
        /// primeiro golpe de cada um. Zera quando o monstro volta ao ponto.
        /// </summary>
        public IReadOnlyList<(int PlayerId, long Damage)> Damage => _damage;

        /// <summary>Soma o dano efetivo do jogador; quantia ≤ 0 não conta.</summary>
        public void AddDamage(int playerId, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            var index = _damage.FindIndex(d => d.PlayerId == playerId);
            if (index < 0)
            {
                _damage.Add((playerId, amount));
            }
            else
            {
                _damage[index] = (playerId, _damage[index].Damage + amount);
            }
        }

        /// <summary>Zera a tabela de dano.</summary>
        public void ClearDamage() => _damage.Clear();
    }
}
