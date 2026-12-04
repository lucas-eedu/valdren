using Valdren.Server.Parties;
using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Pvp;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// PvP na zona (#238), sem rede (ver <c>docs/tecnico/pvp.md</c>): quem pode
/// bater em quem, a marcação, o karma na morte por jogador, as skills, a
/// recusa do NPC e o <see cref="EntityPvpStatus"/>. O tempo vem do
/// <see cref="FakeClock"/>, o sorteio é fixo (dano = base) e as classes são as
/// reais com as skills de teste. Ana (sessão 1) fica em (5, 5) e Brann
/// (sessão 2) em (6, 5).
/// </summary>
public class PvpZoneTests
{
    private const string ZoneId = "zona-pvp";
    private const int Tick = 50;
    private const string Tonic = "tonico-de-cicatriz";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    /// <summary>Grupos fixos: cada grupo é a lista das sessões.</summary>
    private sealed class FixedParties(params long[][] parties) : IPartyLookup
    {
        public IReadOnlyList<long> MembersOf(long sessionId) =>
            parties.FirstOrDefault(p => p.Contains(sessionId)) ?? [];
    }

    private static ZoneGrid Open(int width, int height) =>
        ZoneGrid.FromRows(Enumerable.Repeat(new string('.', width), height).ToArray());

    private Zone CreateZone(bool isSafe = false, string id = ZoneId) =>
        new(id, Open(60, 20), 5, 5, _clock, _sessions, ids: _ids, isSafe: isSafe, random: new FixedCombatRandom(10));

    /// <summary>Jogador da classe, com as skills de teste dela, inventário e estado de PvP próprios.</summary>
    private static PlayerCombatant Combatant(
        int level = 20, int? hp = null, PvpState? pvp = null, string classId = "dk")
    {
        Assert.True(TestSkills.Data.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, level);
        return new PlayerCombatant(
            level,
            stats,
            Vitals.FromStats(stats, hp),
            cls.BasicAttack,
            cls.Id,
            LearnedSkills: TestSkills.Data.Skills.Where(s => s.ClassId == cls.Id).Select(s => s.Id).ToArray(),
            Inventory: new Inventory(TestSkills.Data),
            Pvp: pvp ?? new PvpState());
    }

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    private EntityDamaged[] Damage(long sessionId) => Sent<EntityDamaged>(sessionId);

    private static ZoneEntityInfo BySession(Zone zone, long sessionId)
    {
        Assert.True(zone.TryGetEntity(sessionId, out var info));
        return info;
    }

    private static PvpState Flagged(TimeSpan now) => new() { FlaggedUntil = now + PvpRules.FlagDuration };

    private static SkillData Skill(string id) => TestSkills.Get(id);

    // Quem pode bater em quem

    [Fact]
    public void SafeZone_NobodyHits_EvenForcedOrAgainstKarma()
    {
        var zone = CreateZone(isSafe: true);
        zone.Join(1, "Ana", Combatant());
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(pvp: new PvpState(100)));

        zone.SetTarget(1, brann);
        Advance(zone, 2000);
        zone.ForceAttack(1, brann);
        Advance(zone, 2000);

        Assert.Empty(Damage(1));
        Assert.Equal(PvpStatus.Normal, zone.PvpStatusOf(1));
    }

    [Fact]
    public void BelowLevel20_NobodyHits()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant(level: 19));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(pvp: new PvpState(100)));
        zone.ForceAttack(1, brann);
        Advance(zone, 2000);
        Assert.Empty(Damage(1));

        var zone2 = CreateZone(id: "zona-pvp-2");
        zone2.Join(3, "Bia", Combatant());
        var caio = zone2.JoinAt(4, "Caio", 6, 5, Combatant(level: 19, pvp: new PvpState(100)));
        zone2.ForceAttack(3, caio);
        Advance(zone2, 2000);
        Assert.Empty(Damage(3));
    }

    [Fact]
    public void NormalPlayer_IsHitOnlyWithForceAttack_AndTheHitFlagsAndPutsBothInCombat()
    {
        var zone = CreateZone();
        var anaPvp = new PvpState();
        var ana = zone.Join(1, "Ana", Combatant(pvp: anaPvp));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant());

        zone.SetTarget(1, brann);
        Advance(zone, 2000);
        Assert.Empty(Damage(1));
        Assert.False(BySession(zone, 1).InCombat);

        zone.ForceAttack(1, brann);
        Advance(zone);

        var hit = Assert.Single(Damage(1));
        Assert.Equal((ana, brann), (hit.AttackerId, hit.TargetId));
        Assert.Contains(hit, Damage(2));
        Assert.True(BySession(zone, 2).CurrentHp < BySession(zone, 2).MaxHp);
        Assert.Contains(2L, zone.DamagedSessions);
        Assert.True(BySession(zone, 1).InCombat);
        Assert.True(BySession(zone, 2).InCombat);
        Assert.Equal(_clock.Elapsed + PvpRules.FlagDuration, anaPvp.FlaggedUntil);
        Assert.Equal(PvpStatus.Flagged, zone.PvpStatusOf(1));
        Assert.Equal([new EntityPvpStatus(ana, PvpStatus.Flagged)], Sent<EntityPvpStatus>(1));
        Assert.Equal([new EntityPvpStatus(ana, PvpStatus.Flagged)], Sent<EntityPvpStatus>(2));
    }

    [Fact]
    public void FlaggedAndKarmaPlayers_AreHitWithSelectTarget()
    {
        var zone = CreateZone();
        var anaPvp = new PvpState();
        zone.Join(1, "Ana", Combatant(pvp: anaPvp));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(pvp: Flagged(_clock.Elapsed + TimeSpan.FromSeconds(10))));

        zone.SetTarget(1, brann);
        Advance(zone);
        Assert.Single(Damage(1));
        Assert.NotNull(anaPvp.FlaggedUntil); // bater em marcado marca

        var zone2 = CreateZone(id: "zona-pvp-2");
        var biaPvp = new PvpState();
        zone2.Join(3, "Bia", Combatant(pvp: biaPvp));
        var caio = zone2.JoinAt(4, "Caio", 6, 5, Combatant(pvp: new PvpState(100)));

        zone2.SetTarget(3, caio);
        Advance(zone2);
        Assert.Single(Damage(3));
        Assert.Null(biaPvp.FlaggedUntil); // bater em quem tem karma não marca
        Assert.Equal(PvpStatus.Normal, zone2.PvpStatusOf(3));
    }

    [Fact]
    public void PartyMember_IsNeverHit()
    {
        var zone = CreateZone();
        zone.SetParties(new FixedParties([1, 2]));
        zone.Join(1, "Ana", Combatant());
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(pvp: new PvpState(100)));

        zone.ForceAttack(1, brann);
        Advance(zone, 2000);

        Assert.Empty(Damage(1));
    }

    [Fact]
    public void ForceAttack_IgnoresWhatIsNotAnotherVisiblePlayer()
    {
        var zone = CreateZone();
        var ana = zone.Join(1, "Ana", Combatant());
        var monster = zone.AddCreature(EntityKind.Monster, "Javali", 3, 7, 5, new CharacterStats(100, 1, 20, 0, 2, 1, 2000, 1, 0, 0));
        var far = zone.JoinAt(2, "Brann", 55, 5, Combatant());

        zone.ForceAttack(1, monster);
        zone.ForceAttack(1, ana);
        zone.ForceAttack(1, far);
        zone.ForceAttack(1, 999);

        Assert.Null(BySession(zone, 1).TargetId);
    }

    [Fact]
    public void SelectTarget_RemovesTheForcing()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant());
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant());
        zone.ForceAttack(1, brann);
        Advance(zone);
        Assert.Single(Damage(1));

        // Escolher o mesmo jogador pelo SelectTarget tira o forçado: Brann (Normal) não apanha mais.
        zone.SetTarget(1, brann);
        Advance(zone, 5000);

        Assert.Single(Damage(1));
        Assert.Equal(brann, BySession(zone, 1).TargetId);
    }

    // Marcação

    [Fact]
    public void Flag_LastsThirtySeconds_RenewedOnEachHit_AndExpiresWithTheStatus()
    {
        var zone = CreateZone();
        var anaPvp = new PvpState();
        var ana = zone.Join(1, "Ana", Combatant(pvp: anaPvp));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant());
        Assert.True(zone.TryGetStats(ana, out var stats));

        zone.ForceAttack(1, brann);
        Advance(zone);
        Assert.Equal(_clock.Elapsed + PvpRules.FlagDuration, anaPvp.FlaggedUntil);

        Advance(zone, stats.AttackIntervalMs);
        Assert.Equal(2, Damage(1).Length);
        Assert.Equal(_clock.Elapsed + PvpRules.FlagDuration, anaPvp.FlaggedUntil);

        zone.ClearTarget(1);
        _sessions.Sends.Clear();
        Advance(zone, (PvpRules.FlagDurationSeconds * 1000) - Tick);
        Assert.Equal(PvpStatus.Flagged, zone.PvpStatusOf(1));
        Assert.Empty(Sent<EntityPvpStatus>(2));

        Advance(zone);
        Assert.Equal(PvpStatus.Normal, zone.PvpStatusOf(1));
        Assert.Null(anaPvp.FlaggedUntil);
        Assert.Equal([new EntityPvpStatus(ana, PvpStatus.Normal)], Sent<EntityPvpStatus>(1));
        Assert.Equal([new EntityPvpStatus(ana, PvpStatus.Normal)], Sent<EntityPvpStatus>(2));
    }

    // Karma na morte

    [Fact]
    public void KillingANormalPlayer_GivesKarma()
    {
        var zone = CreateZone();
        var anaPvp = new PvpState();
        var ana = zone.Join(1, "Ana", Combatant(pvp: anaPvp));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(hp: 1));

        zone.ForceAttack(1, brann);
        Advance(zone);

        Assert.Equal(0, BySession(zone, 2).CurrentHp);
        Assert.Equal([2L], zone.Deaths);
        Assert.Contains(new EntityDied(brann), _sessions.SentTo(1));
        Assert.Equal(PvpRules.KarmaPerKill, anaPvp.Karma);
        Assert.Equal([1L], zone.KarmaChangedSessions);
        Assert.Equal(PvpStatus.Karma, zone.PvpStatusOf(1));
        Assert.Equal(new EntityPvpStatus(ana, PvpStatus.Karma), Sent<EntityPvpStatus>(2).Last());
        Assert.Equal(new EntityPvpStatus(ana, PvpStatus.Karma), Sent<EntityPvpStatus>(1).Last());
    }

    [Fact]
    public void KillingAFlaggedOrKarmaPlayer_GivesNoKarma_AndTheVictimFlagGoes()
    {
        var zone = CreateZone();
        var anaPvp = new PvpState();
        zone.Join(1, "Ana", Combatant(pvp: anaPvp));
        var brannPvp = Flagged(_clock.Elapsed);
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(hp: 1, pvp: brannPvp));
        Advance(zone);

        zone.SetTarget(1, brann);
        Advance(zone);

        Assert.Equal([2L], zone.Deaths);
        Assert.Equal(0, anaPvp.Karma);
        Assert.Empty(zone.KarmaChangedSessions);
        Assert.Null(brannPvp.FlaggedUntil);
        Assert.Equal(PvpStatus.Normal, zone.PvpStatusOf(2));
        Assert.Contains(new EntityPvpStatus(brann, PvpStatus.Normal), _sessions.SentTo(1));

        var zone2 = CreateZone(id: "zona-pvp-2");
        var biaPvp = new PvpState();
        zone2.Join(3, "Bia", Combatant(pvp: biaPvp));
        var caioPvp = new PvpState(50);
        var caio = zone2.JoinAt(4, "Caio", 6, 5, Combatant(hp: 1, pvp: caioPvp));
        zone2.SetTarget(3, caio);
        Advance(zone2);

        Assert.Equal([4L], zone2.Deaths);
        Assert.Equal(0, biaPvp.Karma);
        Assert.Equal(50, caioPvp.Karma); // o karma não cai ao morrer
    }

    [Fact]
    public void WhoStrikesBack_IsFlagged_AndWinningGivesNoKarma()
    {
        var zone = CreateZone();
        var anaPvp = new PvpState();
        var brannPvp = new PvpState();
        var ana = zone.Join(1, "Ana", Combatant(hp: 1, pvp: anaPvp));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(pvp: brannPvp));

        // Ana ataca Brann de propósito e fica marcada.
        zone.ForceAttack(1, brann);
        Advance(zone);
        Assert.Equal(PvpStatus.Flagged, zone.PvpStatusOf(1));

        // Brann revida pelo SelectTarget, fica marcado e mata Ana: sem karma.
        zone.SetTarget(2, ana);
        Advance(zone);

        Assert.Equal([1L], zone.Deaths);
        Assert.NotNull(brannPvp.FlaggedUntil);
        Assert.Equal(0, brannPvp.Karma);
        Assert.Equal(0, anaPvp.Karma);
        Assert.Empty(zone.KarmaChangedSessions);
    }

    // Skills

    [Fact]
    public void SingleTargetSkill_HitsAFlaggedPlayer_ButNotANormalOne()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant());
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant());

        zone.UseSkill(1, Skill("golpe-teste"), "golpe-teste", brann);
        Advance(zone);
        Assert.Equal([new SkillRejected("golpe-teste", SkillRejectReason.InvalidTarget)], Sent<SkillRejected>(1));
        Assert.Empty(Damage(1));

        var zone2 = CreateZone(id: "zona-pvp-2");
        var biaPvp = new PvpState();
        var bia = zone2.Join(3, "Bia", Combatant(pvp: biaPvp));
        var caio = zone2.JoinAt(4, "Caio", 6, 5, Combatant(hp: 1, pvp: Flagged(_clock.Elapsed)));
        zone2.UseSkill(3, Skill("golpe-teste"), "golpe-teste", caio);
        Advance(zone2);

        Assert.Empty(Sent<SkillRejected>(3));
        var hit = Assert.Single(Damage(3));
        Assert.Equal((bia, caio), (hit.AttackerId, hit.TargetId));
        Assert.NotNull(biaPvp.FlaggedUntil);
        Assert.Equal([4L], zone2.Deaths); // a skill de jogador mata
        Assert.Equal(0, biaPvp.Karma); // Caio estava marcado
    }

    [Fact]
    public void ForcedSingleTargetSkill_KillingANormalPlayer_GivesKarma()
    {
        var zone = CreateZone();
        var anaPvp = new PvpState();
        zone.Join(1, "Ana", Combatant(pvp: anaPvp));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(hp: 1));

        // O ForceAttack também vale para a skill (o ataque básico e a skill saem no mesmo passo).
        zone.ForceAttack(1, brann);
        zone.UseSkill(1, Skill("golpe-teste"), "golpe-teste", brann);
        Advance(zone);

        Assert.Empty(Sent<SkillRejected>(1));
        Assert.Equal([2L], zone.Deaths);
        Assert.Equal(PvpRules.KarmaPerKill, anaPvp.Karma);
    }

    [Fact]
    public void Debuff_OnAPlayer_Flags_ButTheAreaSkillNeverHitsPlayers()
    {
        var zone = CreateZone();
        var anaPvp = new PvpState();
        zone.Join(1, "Ana", Combatant(classId: "mago", pvp: anaPvp));
        var brann = zone.JoinAt(2, "Brann", 7, 5, Combatant(pvp: new PvpState(100)));

        // Área no tile de Brann (com karma): nada nele.
        zone.UseSkillAtPoint(1, Skill("area-teste"), "area-teste", 7, 5);
        Advance(zone);
        Assert.Empty(Sent<SkillRejected>(1));
        Assert.Empty(Damage(2));

        // Debuff de alvo único em Brann: vale; bater em quem tem karma não marca.
        zone.UseSkill(1, Skill("lentidao-teste"), "lentidao-teste", brann);
        Advance(zone);
        Assert.Contains(Sent<EffectApplied>(2), e => e.EntityId == brann && e.IsDebuff);
        Assert.Null(anaPvp.FlaggedUntil);
        Assert.True(BySession(zone, 2).InCombat);

        // Num jogador marcado (sem karma), o debuff marca quem lançou.
        var zone2 = CreateZone(id: "zona-pvp-2");
        var biaPvp = new PvpState();
        zone2.Join(3, "Bia", Combatant(classId: "mago", pvp: biaPvp));
        var caio = zone2.JoinAt(4, "Caio", 7, 5, Combatant(pvp: Flagged(_clock.Elapsed)));
        zone2.UseSkill(3, Skill("lentidao-teste"), "lentidao-teste", caio);
        Advance(zone2);
        Assert.Empty(Sent<SkillRejected>(3));
        Assert.NotNull(biaPvp.FlaggedUntil);
    }

    // NPC, item no chão e visão

    [Fact]
    public void Npc_RefusesWhoHasKarma()
    {
        var zone = Zone.FromMap(
            "zona-de-missoes",
            MonsterTestWorld.Map(
                MonsterTestWorld.Open(40, 20),
                [new ZonePoint(1, 1, ZonePointType.Entry, null), new ZonePoint(17, 10, ZonePointType.Npc, "contratante-de-teste")]),
            _clock,
            _sessions,
            ids: _ids,
            gameData: TestQuests.Data);
        zone.JoinAt(1, "Ana", 16, 10, Combatant(pvp: new PvpState(100)));
        zone.JoinAt(2, "Brann", 16, 11, Combatant());
        var npcId = NpcIdOf(zone);

        zone.Interact(1, npcId);
        zone.Interact(2, npcId);

        Assert.Equal([new DialogRejected(DialogRejectReason.Karma)], Sent<DialogRejected>(1));
        Assert.Empty(Sent<DialogShown>(1));
        Assert.False(zone.TryGetOpenDialog(1, out _));
        Assert.Single(Sent<DialogShown>(2));
    }

    private int NpcIdOf(Zone zone)
    {
        var spawned = _sessions.Sends.Select(s => s.Message).OfType<EntitySpawned>().First(s => s.Kind == EntityKind.Npc);
        Assert.True(zone.TryGetEntityById(spawned.EntityId, out _));
        return spawned.EntityId;
    }

    [Fact]
    public void FreeGroundItem_IsPickedUpByAnotherPlayer()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant());
        var brannCombat = Combatant();
        zone.JoinAt(2, "Brann", 6, 5, brannCombat);

        Assert.True(zone.DropFreeLoot(1, Tonic, 2));
        var item = Assert.Single(zone.LootIds);
        zone.Interact(2, item);

        Assert.Empty(Sent<GatherRejected>(2));
        Assert.Equal(2, brannCombat.Inventory!.CountOf(Tonic));
        Assert.Empty(zone.LootIds);
    }

    [Fact]
    public void NewViewer_GetsThePvpStatusRightAfterTheAppearance()
    {
        var zone = CreateZone();
        zone.Join(1, "Ana", Combatant());
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant(pvp: new PvpState(100)));
        var caio = zone.JoinAt(3, "Caio", 7, 5, Combatant());

        var sent = _sessions.SentTo(1);
        var appearance = Array.FindIndex(sent, m => m is EntityAppearance a && a.EntityId == brann);
        Assert.True(appearance >= 0);
        Assert.Equal(new EntityPvpStatus(brann, PvpStatus.Karma), sent[appearance + 1]);
        Assert.DoesNotContain(new EntityPvpStatus(caio, PvpStatus.Normal), sent);
        Assert.Contains(new EntityPvpStatus(brann, PvpStatus.Karma), _sessions.SentTo(2));
    }

    [Fact]
    public void FlagAndKarma_GoAlongOnTheZoneChange()
    {
        var zone = CreateZone();
        var other = CreateZone(id: "outra-zona");
        var anaPvp = new PvpState();
        var ana = zone.Join(1, "Ana", Combatant(pvp: anaPvp));
        var brann = zone.JoinAt(2, "Brann", 6, 5, Combatant());
        zone.ForceAttack(1, brann);
        Advance(zone);
        zone.ClearTarget(1);
        Assert.Equal(PvpStatus.Flagged, zone.PvpStatusOf(1));
        other.JoinAt(3, "Bia", 6, 5, Combatant());
        _sessions.Sends.Clear();

        Assert.True(zone.TryGetTransferState(1, out var combat, out var lastCombatAt, out var skills));
        Assert.Same(anaPvp, combat!.Pvp);
        zone.Leave(1);
        other.Arrive(1, ana, "Ana", 5, 5, inCombat: false, combat, lastCombatAt, skills);

        Assert.Equal(PvpStatus.Flagged, other.PvpStatusOf(1));
        Assert.Contains(new EntityPvpStatus(ana, PvpStatus.Flagged), _sessions.SentTo(3));

        // O prazo segue o mesmo relógio: vence na zona nova.
        Advance(other, PvpRules.FlagDurationSeconds * 1000);
        Assert.Equal(PvpStatus.Normal, other.PvpStatusOf(1));
        Assert.Contains(new EntityPvpStatus(ana, PvpStatus.Normal), _sessions.SentTo(3));

        // O karma é o mesmo estado: muda e o status acompanha na zona nova.
        anaPvp.Karma = 30;
        Assert.True(other.RefreshPvpStatus(1));
        Assert.Equal(PvpStatus.Karma, other.PvpStatusOf(1));
        Assert.Contains(new EntityPvpStatus(ana, PvpStatus.Karma), _sessions.SentTo(3));
    }
}
