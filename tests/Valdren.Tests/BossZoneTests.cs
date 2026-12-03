using Valdren.Server;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Os chefes reais na zona (tarefa 8.7, ver <c>docs/tecnico/chefes.md</c>),
/// sem rede: zona aberta de 60×40 com o chefe no ponto (30, 20), os dados
/// reais de <c>data/</c>, o tempo do <see cref="FakeClock"/>, o dano fixo no
/// meio da variação e o sorteio do comportamento sempre no menor valor. O DK
/// nível 30 tira 87 do Brask e 77 do Arauto por golpe e quase não sente os
/// golpes deles (dano mínimo).
/// </summary>
public class BossZoneTests
{
    private const string ZoneId = "zona-dos-chefes";
    private const string Brask = "brask-o-meio-nome";
    private const string Herald = "arauto-cinzento";
    private const int BossX = 30;
    private const int BossY = 20;
    private const int Tick = 50;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly List<MonsterKill> _kills = [];

    /// <summary>Os dados reais com os monstros trocados.</summary>
    private static GameData DataWith(Func<MonsterData, MonsterData> change)
    {
        var real = TestGameData.Real;
        return new GameData(
            real.Classes, real.Monsters.Select(change), real.Levels, real.Skills, real.Items, real.Dialogs, real.Npcs, real.Quests);
    }

    private Zone Create(string monsterId, GameData? data = null, params ZonePoint[] extra)
    {
        data ??= TestGameData.Real;
        Assert.True(data.TryGetMonster(monsterId, out var monster));
        return Zone.FromMap(
            ZoneId,
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(60, 40),
                [MonsterTestWorld.Point(BossX, BossY, monsterId, level: monster.MinLevel), .. extra]),
            _clock,
            _sessions,
            random: new FixedCombatRandom(10),
            gameData: data,
            behaviorRandom: new FixedCombatRandom(0));
    }

    /// <summary>Perfil de uma classe real, com missões e inventário próprios.</summary>
    private static PlayerCombatant Player(string classId, int level, QuestLog? log = null, int? hp = null)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, level);
        return new PlayerCombatant(
            level,
            stats,
            Vitals.FromStats(stats, hp),
            cls.BasicAttack,
            cls.Id,
            Quests: log ?? new QuestLog(),
            Inventory: new Inventory(TestGameData.Real));
    }

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
        _kills.AddRange(zone.Kills);
    }

    private void AdvanceFor(Zone zone, int milliseconds)
    {
        for (var t = 0; t < milliseconds; t += Tick)
        {
            Advance(zone);
        }
    }

    private void AdvanceUntil(Zone zone, Func<bool> condition, int maxMilliseconds = 60000, Action? beforeEachStep = null)
    {
        for (var t = 0; t < maxMilliseconds && !condition(); t += Tick)
        {
            beforeEachStep?.Invoke();
            Advance(zone);
        }

        Assert.True(condition(), "A condição não aconteceu no tempo esperado.");
    }

    private static MonsterInfo Info(Zone zone, int entityId)
    {
        Assert.True(zone.TryGetMonster(entityId, out var info));
        return info;
    }

    private static int[] MonstersOf(Zone zone, string monsterId) =>
        zone.MonsterIds.Where(id => zone.TryGetMonster(id, out var info) && info.MonsterId == monsterId).ToArray();

    private static bool AtOrBelow(Zone zone, int boss, int percent) =>
        zone.TryGetMonster(boss, out var info) && (long)info.CurrentHp * 100 <= (long)info.MaxHp * percent;

    private static ZoneEntityInfo PlayerInfo(Zone zone, long sessionId)
    {
        Assert.True(zone.TryGetEntity(sessionId, out var info));
        return info;
    }

    /// <summary>Luta do DK nível 30 da sessão 1 contra o Brask até a fase de 50%.</summary>
    private int FightBraskToHalf(Zone zone, int brask)
    {
        AdvanceUntil(
            zone,
            () => AtOrBelow(zone, brask, 50),
            beforeEachStep: () =>
            {
                Assert.Empty(zone.GetBossHelpers(brask));
                zone.SetTarget(1, brask);
            });
        return brask;
    }

    // Brask

    [Fact]
    public void Brask_AtHalfHp_SummonsTwoRaidersChasingHisTarget_AndGetsTheFury()
    {
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 31, 20, Player("dk", 30));

        FightBraskToHalf(zone, brask);

        var boss = Info(zone, brask);
        Assert.InRange(boss.CurrentHp, 1, 130);
        Assert.True(zone.IsBossPhaseTriggered(brask, 0));
        var helpers = zone.GetBossHelpers(brask);
        Assert.Equal(2, helpers.Count);
        Assert.Equal(helpers.Order(), MonstersOf(zone, "saqueador").Order());
        foreach (var id in helpers)
        {
            var helper = Info(zone, id);
            Assert.Equal(("saqueador", 5, MonsterState.Chase, (int?)ana, true, (int?)brask), (helper.MonsterId, helper.Level, helper.State, helper.TargetId, helper.IsSummon, helper.SummonerId));
            Assert.Equal(helper.MaxHp, helper.CurrentHp);
            Assert.InRange(TileDistance.Chebyshev(helper.X, helper.Y, boss.X, boss.Y), 1, Zone.SummonRadiusTiles);
            Assert.Equal((BossX, BossY), (helper.SpawnX, helper.SpawnY));
        }

        // A fúria entra no Brask: o intervalo de 1 600 ms cai 35 %.
        Assert.Contains(zone.GetEffects(brask), e => e.SkillId == "furia-do-meio-nome" && !e.IsDebuff);
        Assert.True(zone.TryGetStats(brask, out var stats));
        Assert.Equal(1040, stats.AttackIntervalMs);
        Assert.Contains(new SkillUsed(brask, "furia-do-meio-nome", brask, boss.X, boss.Y), _sessions.SentTo(1));
        Assert.Contains(new EffectApplied(brask, "furia-do-meio-nome", 0, false, 8000), _sessions.SentTo(1));
    }

    [Fact]
    public void Brask_MoreDamageBelowHalf_DoesNotSummonAgain()
    {
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);
        // DK nível 15 (42 por golpe): depois da fase, o Brask ainda aguenta golpes.
        zone.JoinAt(1, "Ana", 31, 20, Player("dk", 15));
        FightBraskToHalf(zone, brask);
        var hpAtHalf = Info(zone, brask).CurrentHp;

        AdvanceUntil(zone, () => Info(zone, brask).CurrentHp < hpAtHalf, 5000);

        Assert.Equal(2, zone.GetBossHelpers(brask).Count);
        Assert.Equal(2, MonstersOf(zone, "saqueador").Length);
        Assert.Single(_sessions.SentTo(1).OfType<SkillUsed>(), s => s.SkillId == "furia-do-meio-nome");
    }

    [Fact]
    public void Brask_DoesNotChaseFartherThanSixTilesFromHisPoint()
    {
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 34, 20, Player("dk", 30));

        // Ana vai para (40, 20), a 10 do ponto, e fica: com perseguição 10 o Brask a alcançaria.
        zone.SetIntent(1, Direction.East);
        var maxDistance = 0;
        var returned = false;
        AdvanceUntil(
            zone,
            () => returned && Info(zone, brask) is { State: MonsterState.Wander, X: BossX, Y: BossY },
            beforeEachStep: () =>
            {
                if (PlayerInfo(zone, 1).X >= 40)
                {
                    zone.SetIntent(1, Direction.None);
                }

                var info = Info(zone, brask);
                maxDistance = Math.Max(maxDistance, TileDistance.Chebyshev(info.X, info.Y, BossX, BossY));
                returned |= info.State == MonsterState.Return;
            });

        // Sai do raio de 6 com um passo (7) e volta (perseguição 6 desde a issue #148).
        Assert.InRange(maxDistance, 1, 7);
        Assert.Equal(40, PlayerInfo(zone, 1).X);
        Assert.Equal(Info(zone, brask).MaxHp, Info(zone, brask).CurrentHp);
    }

    [Fact]
    public void Brask_BackHome_ResetsTheFight_HelpersVanish_AndANewFightSummonsAgain()
    {
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 31, 20, Player("dk", 30));
        FightBraskToHalf(zone, brask);
        var helpers = zone.GetBossHelpers(brask).ToArray();
        Assert.Equal(2, helpers.Length);

        // Ana foge para longe: o Brask volta ao ponto e os ajudantes somem.
        zone.ClearTarget(1);
        zone.SetIntent(1, Direction.East);
        AdvanceUntil(
            zone,
            () => Info(zone, brask) is { State: MonsterState.Wander, X: BossX, Y: BossY },
            beforeEachStep: () =>
            {
                // Em (45, 20): fora da caixa de busca dos dois, mas ainda vendo o Brask (a IA só roda à vista).
                if (PlayerInfo(zone, 1).X >= 45)
                {
                    zone.SetIntent(1, Direction.None);
                }
            });

        var boss = Info(zone, brask);
        Assert.Equal(boss.MaxHp, boss.CurrentHp);
        Assert.Empty(zone.GetEffects(brask));
        Assert.True(zone.TryGetStats(brask, out var stats));
        Assert.Equal(1600, stats.AttackIntervalMs);
        Assert.False(zone.IsBossPhaseTriggered(brask, 0));
        Assert.Empty(zone.GetBossHelpers(brask));
        Assert.Equal([brask], zone.MonsterIds);
        Assert.All(helpers, id => Assert.False(zone.TryGetMonster(id, out _)));
        Assert.Empty(_kills);

        // Os ajudantes não reaparecem.
        AdvanceFor(zone, 60000);
        Assert.Equal([brask], zone.MonsterIds);
        Assert.Empty(zone.SpawnPoints.SelectMany(p => p.PendingRespawns));

        // Luta nova: a fase dispara de novo.
        AdvanceUntil(
            zone,
            () => zone.GetBossHelpers(brask).Count == 2,
            beforeEachStep: () =>
            {
                zone.SetIntent(1, PlayerInfo(zone, 1).X > 31 ? Direction.West : Direction.None);
                zone.SetTarget(1, brask);
            });
        Assert.True(zone.IsBossPhaseTriggered(brask, 0));
        Assert.True(AtOrBelow(zone, brask, 50));
    }

    [Fact]
    public void Brask_Death_MakesTheHelpersVanishWithoutKills()
    {
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 31, 20, Player("dk", 30));
        FightBraskToHalf(zone, brask);
        var helpers = zone.GetBossHelpers(brask).ToArray();

        AdvanceUntil(zone, () => !zone.TryGetMonster(brask, out _), beforeEachStep: () => zone.SetTarget(1, brask));

        Assert.Empty(zone.MonsterIds);
        Assert.All(helpers, id => Assert.Contains(new EntityDespawned(id), _sessions.SentTo(1)));
        Assert.Equal([Brask], _kills.Select(k => k.MonsterId));
    }

    [Fact]
    public void SummonedRaider_Killed_GivesNoKillNoDefeatProgressAndDoesNotRespawn()
    {
        var log = new QuestLog([new QuestProgressEntry("o-acampamento-do-vau", [0, 0])]);
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 31, 20, Player("dk", 30, log));
        FightBraskToHalf(zone, brask);
        var helper = zone.GetBossHelpers(brask)[0];
        _sessions.Sends.Clear();

        AdvanceUntil(zone, () => !zone.TryGetMonster(helper, out _), beforeEachStep: () => zone.SetTarget(1, helper));

        Assert.Empty(_kills);
        Assert.True(log.TryGetProgress("o-acampamento-do-vau", out var progress));
        Assert.Equal([0, 0], progress);
        Assert.DoesNotContain(_sessions.SentTo(1).OfType<QuestProgress>(), p => p.QuestId == "o-acampamento-do-vau");
        Assert.Equal([zone.GetBossHelpers(brask)[0]], MonstersOf(zone, "saqueador"));

        // O ajudante morto não volta.
        zone.ClearTarget(1);
        AdvanceFor(zone, 60000);
        Assert.True(MonstersOf(zone, "saqueador").Length <= 1);
        Assert.DoesNotContain(helper, zone.MonsterIds);
    }

    [Fact]
    public void Brask_Death_CreditsTheBossAndTheLetterToEveryoneWhoHitHim_TheKillOnlyToTheRecipient()
    {
        var biaLog = new QuestLog([new QuestProgressEntry("o-meio-nome", [0, 0])]);
        var anaLog = new QuestLog([new QuestProgressEntry("o-meio-nome", [0, 0])]);
        var bia = Player("dk", 10, biaLog);
        var ana = Player("dk", 30, anaLog);
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);

        // Bia (sem grupo com Ana) bate primeiro, mas menos.
        zone.JoinAt(1, "Bia", 29, 20, bia);
        zone.JoinAt(2, "Ana", 31, 20, ana);
        AdvanceUntil(
            zone,
            () => !zone.TryGetMonster(brask, out _),
            beforeEachStep: () =>
            {
                zone.SetTarget(1, brask);
                zone.SetTarget(2, brask);
            });

        Assert.Equal([(2L, Brask)], _kills.Select(k => (k.SessionId, k.MonsterId)));
        Assert.True(anaLog.TryGetProgress("o-meio-nome", out var anaProgress));
        Assert.Equal([1, 1], anaProgress);
        Assert.Equal(1, ana.Inventory!.CountOf("carta-de-brask"));
        // Bia não recebe o abate, mas recebe o chefe e, logo depois, a carta (#132).
        Assert.True(biaLog.TryGetProgress("o-meio-nome", out var biaProgress));
        Assert.Equal([1, 1], biaProgress);
        Assert.Equal(1, bia.Inventory!.CountOf("carta-de-brask"));
        Assert.Equal(
            [new QuestProgress("o-meio-nome", 0, 1), new QuestProgress("o-meio-nome", 1, 1)],
            _sessions.SentTo(1).OfType<QuestProgress>());
        Assert.Single(_sessions.SentTo(2).OfType<QuestProgress>(), p => p == new QuestProgress("o-meio-nome", 0, 1));
        Assert.Single(_sessions.SentTo(2).OfType<QuestProgress>(), p => p == new QuestProgress("o-meio-nome", 1, 1));
    }

    [Fact]
    public void Brask_Death_PlayerWithoutTheQuest_GetsNoLetter()
    {
        var anaLog = new QuestLog([new QuestProgressEntry("o-meio-nome", [0, 0])]);
        var bia = Player("dk", 10);
        var ana = Player("dk", 30, anaLog);
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);

        // Bia bate no Brask sem ter a missão ativa.
        zone.JoinAt(1, "Bia", 29, 20, bia);
        zone.JoinAt(2, "Ana", 31, 20, ana);
        AdvanceUntil(
            zone,
            () => !zone.TryGetMonster(brask, out _),
            beforeEachStep: () =>
            {
                zone.SetTarget(1, brask);
                zone.SetTarget(2, brask);
            });

        Assert.Equal([(2L, Brask)], _kills.Select(k => (k.SessionId, k.MonsterId)));
        Assert.Equal(0, bia.Inventory!.CountOf("carta-de-brask"));
        Assert.Empty(_sessions.SentTo(1).OfType<QuestProgress>());
        Assert.Equal(1, ana.Inventory!.CountOf("carta-de-brask"));
    }

    [Fact]
    public void Brask_Death_PlayerWithTheLetterAlreadyAtTheMaximum_GetsNoOther()
    {
        var biaLog = new QuestLog([new QuestProgressEntry("o-meio-nome", [0, 1])]);
        var bia = Player("dk", 10, biaLog);
        Assert.True(bia.Inventory!.TryAdd("carta-de-brask", 1).Success);
        var ana = Player("dk", 30, new QuestLog([new QuestProgressEntry("o-meio-nome", [0, 0])]));
        var zone = Create(Brask);
        var brask = Assert.Single(zone.MonsterIds);

        zone.JoinAt(1, "Bia", 29, 20, bia);
        zone.JoinAt(2, "Ana", 31, 20, ana);
        AdvanceUntil(
            zone,
            () => !zone.TryGetMonster(brask, out _),
            beforeEachStep: () =>
            {
                zone.SetTarget(1, brask);
                zone.SetTarget(2, brask);
            });

        Assert.True(biaLog.TryGetProgress("o-meio-nome", out var biaProgress));
        Assert.Equal([1, 1], biaProgress);
        Assert.Equal(1, bia.Inventory.CountOf("carta-de-brask"));
        Assert.Equal([new QuestProgress("o-meio-nome", 0, 1)], _sessions.SentTo(1).OfType<QuestProgress>());
        Assert.Equal(1, ana.Inventory!.CountOf("carta-de-brask"));
    }

    [Fact]
    public void Brask_Death_EveryoneInTheDamageTableDead_AllGetTheBossAndTheLetter_WithoutKills()
    {
        // O Brask cai com um golpe e meio do DK nível 30: Bia bate primeiro e deixa meio golpe, Ana o derruba.
        Assert.True(TestGameData.Real.TryGetClass("dk", out var dk));
        Assert.True(TestGameData.Real.TryGetMonster(Brask, out var real));
        var hit = DamageCalculator.Compute(dk.BasicAttack, StatCalculator.Compute(dk, 30), real.StatsAt(real.MinLevel), new FixedCombatRandom(10));
        var data = DataWith(m => m.Id == Brask ? m with { Level1 = m.Level1! with { MaxHp = hit + (hit / 2) } } : m);

        // Um Morto das Granjas (agressivo) ao lado de cada um: no mesmo passo, os dois atacam e derrubam Bia e Ana (vida 1).
        var zone = Create(
            Brask,
            data,
            MonsterTestWorld.Point(28, 20, "morto-das-granjas", level: 6),
            MonsterTestWorld.Point(32, 20, "morto-das-granjas", level: 6));
        var brask = MonstersOf(zone, Brask).Single();
        Assert.Equal(hit + (hit / 2), Info(zone, brask).MaxHp);
        var biaLog = new QuestLog([new QuestProgressEntry("o-meio-nome", [0, 0])]);
        var anaLog = new QuestLog([new QuestProgressEntry("o-meio-nome", [0, 0])]);
        var bia = Player("dk", 30, biaLog, hp: 1);
        var ana = Player("dk", 30, anaLog, hp: 1);
        zone.JoinAt(1, "Bia", 29, 20, bia);
        zone.JoinAt(2, "Ana", 31, 20, ana);
        zone.SetTarget(1, brask);
        zone.SetTarget(2, brask);

        Advance(zone);

        Assert.False(zone.TryGetMonster(brask, out _));
        Assert.Equal([1L, 2L], zone.Deaths.Order());
        Assert.True(bia.Vitals.IsDead);
        Assert.True(ana.Vitals.IsDead);
        Assert.Empty(_kills);
        Assert.True(biaLog.TryGetProgress("o-meio-nome", out var biaProgress));
        Assert.Equal([1, 1], biaProgress);
        Assert.Equal(1, bia.Inventory!.CountOf("carta-de-brask"));
        Assert.True(anaLog.TryGetProgress("o-meio-nome", out var anaProgress));
        Assert.Equal([1, 1], anaProgress);
        Assert.Equal(1, ana.Inventory!.CountOf("carta-de-brask"));
    }

    [Theory]
    [InlineData(Brask, 120000)]
    [InlineData(Herald, 300000)]
    public void Boss_RespawnsAtTheFirstStepAfterItsTime(string monsterId, int respawnMs)
    {
        // O Arauto com pouca vida, para cair num golpe; o tempo de reaparecer é o dos dados.
        var data = DataWith(m => m.Id == Herald ? m with { Level1 = m.Level1! with { MaxHp = 50 } } : m);
        var zone = Create(monsterId, data);
        var boss = Assert.Single(zone.MonsterIds);
        Assert.True(data.TryGetMonster(monsterId, out var monster));
        Assert.Equal(respawnMs, monster.RespawnMs);
        zone.JoinAt(1, "Ana", 31, 20, Player("dk", 30));

        AdvanceUntil(zone, () => !zone.TryGetMonster(boss, out _), beforeEachStep: () => zone.SetTarget(1, boss));
        var diedAt = _clock.Elapsed;
        Assert.Empty(MonstersOf(zone, monsterId));

        AdvanceFor(zone, respawnMs - Tick);
        Assert.Equal(diedAt + TimeSpan.FromMilliseconds(respawnMs - Tick), _clock.Elapsed);
        Assert.Empty(MonstersOf(zone, monsterId));

        Advance(zone);
        var back = Assert.Single(MonstersOf(zone, monsterId));
        Assert.NotEqual(boss, back);
        Assert.Empty(zone.GetBossHelpers(back));
    }

    // O Arauto Cinzento

    [Fact]
    public void Herald_SummonsTwoDeadAt66Percent_AndTwoMoreAt33Percent()
    {
        var zone = Create(Herald);
        var herald = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 31, 20, Player("dk", 30));

        AdvanceUntil(
            zone,
            () => AtOrBelow(zone, herald, 66),
            beforeEachStep: () =>
            {
                Assert.Empty(zone.GetBossHelpers(herald));
                zone.SetTarget(1, herald);
            });
        Assert.Equal(2, zone.GetBossHelpers(herald).Count);
        Assert.True(zone.IsBossPhaseTriggered(herald, 0));
        Assert.False(zone.IsBossPhaseTriggered(herald, 1));

        AdvanceUntil(
            zone,
            () => AtOrBelow(zone, herald, 33),
            beforeEachStep: () =>
            {
                Assert.Equal(2, zone.GetBossHelpers(herald).Count);
                zone.SetTarget(1, herald);
            });
        var helpers = zone.GetBossHelpers(herald);
        Assert.Equal(4, helpers.Count);
        Assert.True(zone.IsBossPhaseTriggered(herald, 1));
        Assert.All(helpers, id =>
        {
            var helper = Info(zone, id);
            Assert.Equal(("morto-das-granjas", 8, true, (int?)herald), (helper.MonsterId, helper.Level, helper.IsSummon, helper.SummonerId));
        });
        Assert.Equal(ana, Info(zone, herald).TargetId);
    }

    [Fact]
    public void Herald_OneHitAcrossBothThresholds_TriggersBothPhases()
    {
        // Vida máxima = um golpe do DK nível 30 + um quarto dele: o primeiro golpe deixa 20 %.
        Assert.True(TestGameData.Real.TryGetClass("dk", out var dk));
        Assert.True(TestGameData.Real.TryGetMonster(Herald, out var real));
        var hit = DamageCalculator.Compute(dk.BasicAttack, StatCalculator.Compute(dk, 30), real.StatsAt(10), new FixedCombatRandom(10));
        var data = DataWith(m => m.Id == Herald ? m with { Level1 = m.Level1! with { MaxHp = hit + (hit / 4) } } : m);
        var zone = Create(Herald, data);
        var herald = Assert.Single(zone.MonsterIds);
        zone.JoinAt(1, "Ana", 31, 20, Player("dk", 30));
        zone.SetTarget(1, herald);

        Advance(zone);

        Assert.Equal(hit / 4, Info(zone, herald).CurrentHp);
        Assert.True(zone.IsBossPhaseTriggered(herald, 0));
        Assert.True(zone.IsBossPhaseTriggered(herald, 1));
        Assert.Equal(4, zone.GetBossHelpers(herald).Count);
        Assert.Equal(4, MonstersOf(zone, "morto-das-granjas").Length);
    }

    [Fact]
    public void Herald_RainsOnThePlayerTile_OutsideTheBasicAttackTurn_AndNeverHitsMonsters()
    {
        var zone = Create(Herald, null, MonsterTestWorld.Point(34, 20, "coelho-de-chifre", level: 1));
        var herald = MonstersOf(zone, Herald).Single();
        var rabbit = MonstersOf(zone, "coelho-de-chifre").Single();
        var ana = zone.JoinAt(1, "Ana", 33, 20, Player("dk", 30));

        SkillUsed[] Rains() =>
            _sessions.SentTo(1).OfType<SkillUsed>().Where(s => s.CasterId == herald && s.SkillId == "chuva-de-cinzas").ToArray();
        EntityDamaged[] HeraldHits() =>
            _sessions.SentTo(1).OfType<EntityDamaged>().Where(d => d.AttackerId == herald).ToArray();

        // t = 50: o Arauto vê Ana a 3 tiles, lança a chuva no tile dela e ainda dá o ataque básico.
        Advance(zone);
        Assert.Equal([new SkillUsed(herald, "chuva-de-cinzas", 0, 33, 20)], Rains());
        Assert.Equal([ana, ana], HeraldHits().Select(d => d.TargetId));
        Assert.Contains(1L, zone.DamagedSessions);

        // Básicos em 2 050, 4 050 e 6 050; a recarga da chuva (8 000 ms) vence em 8 050.
        AdvanceFor(zone, 7950);
        Assert.Single(Rains());
        Assert.Equal(5, HeraldHits().Length);
        Advance(zone);
        Assert.Equal(2, Rains().Length);
        Assert.Equal(7, HeraldHits().Length);

        // O coelho ao lado de Ana, dentro do raio, nunca leva dano.
        Assert.DoesNotContain(_sessions.SentTo(1).OfType<EntityDamaged>(), d => d.TargetId == rabbit);
        Assert.Equal(Info(zone, rabbit).MaxHp, Info(zone, rabbit).CurrentHp);
        Assert.Empty(zone.GetBossHelpers(herald));
    }

    [Fact]
    public void Herald_ChasesWhoDealtTheMostDamage_NotWhoHeSawFirst()
    {
        var zone = Create(Herald);
        var herald = Assert.Single(zone.MonsterIds);
        var bia = zone.JoinAt(1, "Bia", 29, 20, Player("dk", 10));
        var ana = zone.JoinAt(2, "Ana", 31, 20, Player("dk", 30));

        // Sem golpes: os dois estão a 1 tile, e o Arauto vê primeiro Bia, a primeira na ordem.
        Advance(zone);
        Assert.Equal((MonsterState.Chase, (int?)bia), (Info(zone, herald).State, Info(zone, herald).TargetId));

        // Os dois batem; Ana tira mais e vira o alvo.
        zone.SetTarget(1, herald);
        zone.SetTarget(2, herald);
        Advance(zone);

        Assert.Equal((MonsterState.Chase, (int?)ana), (Info(zone, herald).State, Info(zone, herald).TargetId));
    }

    [Fact]
    public void Herald_HelpersTargetDies_HelpersVanishWithoutKills_WhileHeKeepsFighting()
    {
        var zone = Create(Herald);
        var herald = Assert.Single(zone.MonsterIds);
        var bia = zone.JoinAt(1, "Bia", 29, 20, Player("dk", 10));
        var anaCombat = Player("dk", 30);
        var ana = zone.JoinAt(2, "Ana", 31, 20, anaCombat);

        AdvanceUntil(
            zone,
            () => AtOrBelow(zone, herald, 66),
            beforeEachStep: () =>
            {
                zone.SetTarget(1, herald);
                zone.SetTarget(2, herald);
            });
        var helpers = zone.GetBossHelpers(herald).ToArray();
        Assert.Equal(2, helpers.Length);
        Assert.All(helpers, id => Assert.Equal((MonsterState.Chase, (int?)ana), (Info(zone, id).State, Info(zone, id).TargetId)));
        Assert.Equal(ana, Info(zone, herald).TargetId);

        // Ana fica com 1 de vida e para de bater; o próximo golpe a derruba.
        zone.ClearTarget(1);
        zone.ClearTarget(2);
        Assert.True(anaCombat.Vitals.TakeDamage(anaCombat.Vitals.CurrentHp - 1));
        _sessions.Sends.Clear();
        AdvanceUntil(zone, () => zone.Deaths.Contains(2L), 10000);

        // No mesmo passo da morte, os ajudantes somem, sem abate; o Arauto segue lutando, agora contra Bia.
        Assert.DoesNotContain(1L, zone.Deaths);
        Assert.All(helpers, id =>
        {
            Assert.False(zone.TryGetMonster(id, out _));
            Assert.Contains(new EntityDespawned(id), _sessions.SentTo(1));
        });
        Assert.Empty(zone.GetBossHelpers(herald));
        Assert.Equal([herald], zone.MonsterIds);
        Assert.Empty(_kills);
        var boss = Info(zone, herald);
        Assert.Equal((MonsterState.Chase, (int?)bia), (boss.State, boss.TargetId));
        Assert.True(zone.IsBossPhaseTriggered(herald, 0));

        // Os ajudantes não reaparecem.
        AdvanceFor(zone, 60000);
        Assert.Empty(MonstersOf(zone, "morto-das-granjas"));
        Assert.Empty(zone.SpawnPoints.SelectMany(p => p.PendingRespawns));
        Assert.Empty(_kills);
    }

    [Fact]
    public void Herald_HelperOutOfItsChaseRadius_VanishesInsteadOfReturning_WhileHeKeepsFighting()
    {
        // O Morto das Granjas com perseguição 0: fora do tile do ponto, o ajudante desiste no primeiro passo da IA.
        var data = DataWith(m => m.Id == "morto-das-granjas" ? m with { ChaseRadiusTiles = 0 } : m);
        var zone = Create(Herald, data);
        var herald = Assert.Single(zone.MonsterIds);
        var ana = zone.JoinAt(1, "Ana", 31, 20, Player("dk", 30));

        AdvanceUntil(
            zone,
            () => zone.GetBossHelpers(herald).Count == 2,
            beforeEachStep: () => zone.SetTarget(1, herald));
        var helpers = zone.GetBossHelpers(herald).ToArray();
        Assert.All(helpers, id => Assert.NotEqual((BossX, BossY), (Info(zone, id).X, Info(zone, id).Y)));
        zone.ClearTarget(1);
        _sessions.Sends.Clear();

        Advance(zone);

        Assert.All(helpers, id =>
        {
            Assert.False(zone.TryGetMonster(id, out _));
            Assert.Contains(new EntityDespawned(id), _sessions.SentTo(1));
        });
        Assert.Empty(zone.GetBossHelpers(herald));
        Assert.Equal([herald], zone.MonsterIds);
        Assert.Empty(_kills);
        var boss = Info(zone, herald);
        Assert.Equal((MonsterState.Chase, (int?)ana), (boss.State, boss.TargetId));
        Assert.True(zone.IsBossPhaseTriggered(herald, 0));

        // Os ajudantes não reaparecem.
        AdvanceFor(zone, 60000);
        Assert.Empty(MonstersOf(zone, "morto-das-granjas"));
        Assert.Empty(zone.SpawnPoints.SelectMany(p => p.PendingRespawns));
    }

    [Fact]
    public void Herald_TargetDies_GoesToTheNextByDamage_InsteadOfReturning()
    {
        var zone = Create(Herald);
        var herald = Assert.Single(zone.MonsterIds);
        var bia = zone.JoinAt(1, "Bia", 29, 20, Player("dk", 10));
        zone.JoinAt(2, "Ana", 31, 20, Player("dk", 30, hp: 1));
        zone.SetTarget(1, herald);
        zone.SetTarget(2, herald);

        // Ana bate mais e vira o alvo; o básico do Arauto a derruba (vida 1) e ele passa a Bia.
        Advance(zone);

        Assert.Equal([2L], zone.Deaths);
        var info = Info(zone, herald);
        Assert.Equal((MonsterState.Chase, (int?)bia), (info.State, info.TargetId));

        // Bia sai da zona: sem ninguém na tabela, ele volta ao ponto.
        zone.Leave(1);
        AdvanceUntil(zone, () => Info(zone, herald).State is MonsterState.Return or MonsterState.Wander, 5000);
        Assert.Null(Info(zone, herald).TargetId);
    }
}
