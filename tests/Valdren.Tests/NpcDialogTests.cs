using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// NPCs vindos de pontos <c>npc</c> e o diálogo com escolhas na zona, sem
/// rede (ver <c>docs/tecnico/npcs-e-dialogos.md</c>). Os dados de diálogo são
/// de teste: o nó <c>inicio</c> tem uma escolha só para o nível 5 e uma só
/// para o Mago; o tempo vem do <see cref="FakeClock"/> e a rede é um
/// <see cref="RecordingSessionControl"/>.
/// </summary>
public class NpcDialogTests
{
    private const string ZoneId = "zona-de-npcs";
    private const int Tick = 50;
    private const int NpcX = 10;
    private const int NpcY = 10;
    private const string NpcName = "Ferreira de Teste";

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    private static readonly DialogNodeData Start = new(
        "inicio",
        "Olá, viajante.",
        [
            new DialogChoiceData("Conte mais.", NextNodeId: "detalhe"),
            new DialogChoiceData("Só no nível 5.", NextNodeId: "detalhe", MinLevel: 5),
            new DialogChoiceData("Só para magos.", ActionId: DialogActionIds.Close, ClassId: "mago"),
            new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
        ]);

    private static readonly DialogNodeData Detail = new(
        "detalhe",
        "A forja está fria.",
        [
            new DialogChoiceData("Voltar.", NextNodeId: "inicio"),
            new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
        ]);

    private static GameData Data(params MonsterData[] monsters) => new(
        TestSkills.Data.Classes,
        monsters,
        TestSkills.Data.Levels,
        TestSkills.Data.Skills,
        dialogs: [Start, Detail],
        npcs: [new NpcData("ferreira", NpcName, "inicio")]);

    /// <summary>Zona aberta de 80×20, não segura, com o NPC em (10, 10) e os pontos extras dados.</summary>
    private Zone CreateZone(bool isSafe = false, MonsterData? monster = null, ZonePoint[]? extra = null)
    {
        var points = new List<ZonePoint> { new(NpcX, NpcY, ZonePointType.Npc, "ferreira") };
        points.AddRange(extra ?? []);
        return Zone.FromMap(
            ZoneId,
            MonsterTestWorld.Map(MonsterTestWorld.Open(80, 20), points, isSafe: isSafe),
            _clock,
            _sessions,
            ids: _ids,
            random: new FixedCombatRandom(10),
            gameData: monster is null ? Data() : Data(monster),
            behaviorRandom: new FixedCombatRandom(0));
    }

    /// <summary>Jogador da classe que já aprendeu todas as skills de teste dela.</summary>
    private static PlayerCombatant Combatant(string classId, int level = 1, int? hp = null)
    {
        Assert.True(TestSkills.Data.TryGetClass(classId, out var cls));
        var stats = StatCalculator.Compute(cls, level);
        return new PlayerCombatant(
            level,
            stats,
            Vitals.FromStats(stats, hp),
            cls.BasicAttack,
            cls.Id,
            LearnedSkills: TestSkills.Data.Skills.Where(s => s.ClassId == cls.Id).Select(s => s.Id).ToArray());
    }

    private static int Npc(Zone zone) => Assert.Single(zone.NpcEntityIds);

    private T[] Sent<T>(long sessionId) => _sessions.SentTo(sessionId).OfType<T>().ToArray();

    private DialogRejectReason[] Rejections(long sessionId) => Sent<DialogRejected>(sessionId).Select(r => r.Reason).ToArray();

    private void Advance(Zone zone, int milliseconds = Tick)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));
        zone.Step();
    }

    // Surgimento

    [Fact]
    public void NpcPoint_BecomesAStillNpcAtLevel1WithoutCombatProfile()
    {
        var zone = CreateZone();
        var npc = Npc(zone);

        Assert.True(zone.TryGetEntityById(npc, out var info));
        Assert.Equal((NpcName, NpcX, NpcY, EntityKind.Npc, 1), (info.Name, info.X, info.Y, info.Kind, info.Level));
        Assert.Null(info.CurrentHp);
        Assert.True(zone.TryGetNpcId(npc, out var npcId));
        Assert.Equal("ferreira", npcId);
        Assert.Empty(zone.MonsterIds);
    }

    [Fact]
    public void NpcIsSpawnedForPlayersInTheAreaOfInterestOnly()
    {
        var zone = CreateZone();
        var npc = Npc(zone);

        zone.JoinAt(1, "Ana", 12, 10);
        zone.JoinAt(2, "Bia", 70, 10);

        Assert.Contains(new EntitySpawned(npc, NpcName, NpcX, NpcY, EntityKind.Npc, 1), _sessions.SentTo(1));
        Assert.DoesNotContain(Sent<EntitySpawned>(2), s => s.EntityId == npc);
    }

    // Interagir

    [Fact]
    public void Interact_InRange_ShowsTheStartNodeWithVisibleChoicesToThePlayerOnly()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));
        zone.JoinAt(2, "Bia", 11, 10, Combatant("dk"));
        _sessions.Sends.Clear();

        zone.Interact(1, npc);

        Assert.Equal(
            new IServerMessage[] { new DialogShown(npc, NpcName, "Olá, viajante.", ["Conte mais.", "Até logo."]) },
            _sessions.SentTo(1));
        Assert.Empty(_sessions.SentTo(2));
        Assert.True(zone.TryGetOpenDialog(1, out var open));
        Assert.Equal((npc, "inicio"), (open.NpcEntityId, open.NodeId));
        Assert.Equal([0, 3], open.VisibleChoices);
        Assert.False(zone.TryGetOpenDialog(2, out _));
    }

    [Theory]
    [InlineData(13, 10)]
    [InlineData(7, 7)]
    [InlineData(13, 13)]
    public void Interact_AtExactlyThreeTiles_IsAccepted(int x, int y)
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", x, y, Combatant("dk"));

        zone.Interact(1, Npc(zone));

        Assert.Single(Sent<DialogShown>(1));
        Assert.Empty(Rejections(1));
    }

    [Theory]
    [InlineData(14, 10)]
    [InlineData(6, 13)]
    public void Interact_BeyondThreeTiles_IsOutOfRange(int x, int y)
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", x, y, Combatant("dk"));

        zone.Interact(1, Npc(zone));

        Assert.Equal([DialogRejectReason.OutOfRange], Rejections(1));
        Assert.Empty(Sent<DialogShown>(1));
        Assert.False(zone.TryGetOpenDialog(1, out _));
    }

    [Fact]
    public void Interact_InvalidTargets_AreRejected()
    {
        var zone = CreateZone();
        var ana = zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));
        var bia = zone.JoinAt(2, "Bia", 11, 10, Combatant("dk"));
        var javali = zone.AddCreature(EntityKind.Monster, "Javali", 2, 12, 11, new CharacterStats(100, 1, 5, 0, 2, 1, 2000, 1, 0, 0));

        zone.Interact(1, ana);
        zone.Interact(1, bia);
        zone.Interact(1, javali);
        zone.Interact(1, 9999);

        Assert.Equal(
            [
                DialogRejectReason.InvalidTarget,
                DialogRejectReason.InvalidTarget,
                DialogRejectReason.InvalidTarget,
                DialogRejectReason.InvalidTarget,
            ],
            Rejections(1));
        Assert.Empty(Sent<DialogShown>(1));
    }

    [Fact]
    public void Interact_NpcOutsideTheAreaOfInterest_IsInvalidTarget()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 70, 10, Combatant("dk"));

        zone.Interact(1, Npc(zone));

        Assert.Equal([DialogRejectReason.InvalidTarget], Rejections(1));
    }

    [Fact]
    public void Interact_NpcOfAnotherZone_IsInvalidTarget()
    {
        var other = CreateZone();
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));

        zone.Interact(1, Npc(other));

        Assert.Equal([DialogRejectReason.InvalidTarget], Rejections(1));
    }

    [Fact]
    public void Interact_InASafeZone_Works()
    {
        var zone = CreateZone(isSafe: true);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));

        zone.Interact(1, Npc(zone));

        Assert.Single(Sent<DialogShown>(1));
    }

    [Fact]
    public void Interact_AgainReplacesTheOpenDialogWithTheStartNode()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));
        zone.Interact(1, npc);
        zone.ChooseDialogOption(1, 0);

        zone.Interact(1, npc);

        Assert.Equal(["inicio", "detalhe", "inicio"], Sent<DialogShown>(1).Select(s => s.Text == "Olá, viajante." ? "inicio" : "detalhe"));
        Assert.True(zone.TryGetOpenDialog(1, out var open));
        Assert.Equal("inicio", open.NodeId);
    }

    [Fact]
    public void DeadPlayer_RequestsAreIgnoredWithoutAnswer()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk", hp: 0));
        _sessions.Sends.Clear();

        zone.Interact(1, npc);
        zone.ChooseDialogOption(1, 0);
        zone.Interact(99, npc);

        Assert.Empty(_sessions.Sends);
    }

    // Escolher

    [Fact]
    public void Choose_Next_ShowsTheNextNodeAndBackAgain()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));
        zone.Interact(1, npc);

        zone.ChooseDialogOption(1, 0);

        Assert.Equal(new DialogShown(npc, NpcName, "A forja está fria.", ["Voltar.", "Até logo."]), Sent<DialogShown>(1)[^1]);

        zone.ChooseDialogOption(1, 0);

        Assert.Equal(new DialogShown(npc, NpcName, "Olá, viajante.", ["Conte mais.", "Até logo."]), Sent<DialogShown>(1)[^1]);
        Assert.Empty(Rejections(1));
    }

    [Fact]
    public void Choose_Close_SendsDialogClosedAndForgetsTheDialog()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));
        zone.Interact(1, npc);
        _sessions.Sends.Clear();

        zone.ChooseDialogOption(1, 1);

        Assert.Equal(new IServerMessage[] { new DialogClosed(npc) }, _sessions.SentTo(1));
        Assert.False(zone.TryGetOpenDialog(1, out _));

        zone.ChooseDialogOption(1, 0);

        Assert.Equal([DialogRejectReason.NoDialogOpen], Rejections(1));
    }

    [Fact]
    public void Choose_WithoutOpenDialog_IsNoDialogOpen()
    {
        var zone = CreateZone();
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));

        zone.ChooseDialogOption(1, 0);

        Assert.Equal([DialogRejectReason.NoDialogOpen], Rejections(1));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void Choose_IndexOutsideTheVisibleList_IsInvalidChoiceAndKeepsTheDialog(int index)
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));
        zone.Interact(1, npc);

        zone.ChooseDialogOption(1, index);

        Assert.Equal([DialogRejectReason.InvalidChoice], Rejections(1));
        Assert.True(zone.TryGetOpenDialog(1, out var open));
        Assert.Equal("inicio", open.NodeId);
        Assert.Empty(Sent<DialogClosed>(1));
    }

    [Fact]
    public void Conditions_HideChoices_AndIndexesFollowTheVisibleList()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("mago"));
        zone.JoinAt(2, "Bia", 11, 10, Combatant("dk", level: 5));
        zone.JoinAt(3, "Caio", 10, 11, Combatant("mago", level: 5));

        zone.Interact(1, npc);
        zone.Interact(2, npc);
        zone.Interact(3, npc);

        Assert.Equal(["Conte mais.", "Só para magos.", "Até logo."], Assert.Single(Sent<DialogShown>(1)).Choices);
        Assert.Equal(["Conte mais.", "Só no nível 5.", "Até logo."], Assert.Single(Sent<DialogShown>(2)).Choices);
        Assert.Equal(
            ["Conte mais.", "Só no nível 5.", "Só para magos.", "Até logo."],
            Assert.Single(Sent<DialogShown>(3)).Choices);

        // Índice 1 do Mago nível 1 é "Só para magos." (fechar); o do DK nível 5 é "Só no nível 5." (next).
        zone.ChooseDialogOption(1, 1);
        zone.ChooseDialogOption(2, 1);

        Assert.Equal(new DialogClosed(npc), Assert.Single(Sent<DialogClosed>(1)));
        Assert.Equal("A forja está fria.", Sent<DialogShown>(2)[^1].Text);
        Assert.Empty(Sent<DialogClosed>(2));
    }

    [Fact]
    public void Choose_AfterWalkingAway_HasNoDialog()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 13, 10, Combatant("dk"));
        zone.Interact(1, npc);
        zone.SetIntent(1, Direction.East);
        Advance(zone);
        _sessions.Sends.Clear();

        // O passo já fechou o diálogo; uma escolha agora não tem diálogo.
        zone.ChooseDialogOption(1, 0);

        Assert.Equal([DialogRejectReason.NoDialogOpen], Rejections(1));
    }

    // Fechar ao se afastar e ao morrer

    [Fact]
    public void WalkingAway_ClosesInTheSameStepOfTheMove()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        zone.JoinAt(1, "Ana", 12, 10, Combatant("dk"));
        zone.Interact(1, npc);
        zone.SetIntent(1, Direction.East);

        Advance(zone);
        Assert.True(zone.TryGetEntity(1, out var info));
        Assert.Equal(13, info.X);
        Assert.Empty(Sent<DialogClosed>(1));
        _sessions.Sends.Clear();

        Advance(zone, 250);

        Assert.True(zone.TryGetEntity(1, out info));
        Assert.Equal(14, info.X);
        var sent = _sessions.SentTo(1);
        Assert.Contains(new DialogClosed(npc), sent);
        Assert.True(
            Array.FindIndex(sent, m => m is EntityMoved) < Array.IndexOf(sent, new DialogClosed(npc)),
            "O DialogClosed vem depois do EntityMoved do mesmo passo.");
        Assert.False(zone.TryGetOpenDialog(1, out _));

        Advance(zone, 250);
        Assert.Single(Sent<DialogClosed>(1));
    }

    [Fact]
    public void Death_ClosesTheDialog()
    {
        var lobo = MonsterTestWorld.Monster("lobo", MonsterBehavior.Defensive, attack: 500);
        var zone = CreateZone(monster: lobo, extra: [MonsterTestWorld.Point(14, 10, "lobo")]);
        var monster = Assert.Single(zone.MonsterIds);

        // Ana fica a 3 do NPC e ao lado do lobo, que revida o golpe e a mata no mesmo passo.
        zone.JoinAt(1, "Ana", 13, 10, Combatant("dk"));
        zone.Interact(1, Npc(zone));
        Assert.True(zone.TryGetOpenDialog(1, out _));

        zone.UseSkill(1, TestSkills.Get("golpe-teste"), "golpe-teste", monster);
        zone.Step();

        Assert.Equal([1L], zone.Deaths);
        Assert.Contains(new DialogClosed(Npc(zone)), _sessions.SentTo(1));
        Assert.False(zone.TryGetOpenDialog(1, out _));
    }

    // NPC nunca recebe dano

    [Fact]
    public void Npc_IsNeverDamaged_ByBasicAttackOrSkills_InANonSafeZone()
    {
        var zone = CreateZone();
        var npc = Npc(zone);
        Assert.False(zone.IsSafe);
        zone.JoinAt(1, "Ana", 11, 10, Combatant("dk"));
        zone.JoinAt(2, "Lia", 12, 10, Combatant("mago"));

        zone.SetTarget(1, npc);
        zone.UseSkill(1, TestSkills.Get("golpe-teste"), "golpe-teste", npc);
        zone.UseSkillAtPoint(2, TestSkills.Get("area-teste"), "area-teste", NpcX, NpcY);
        for (var i = 0; i < 60; i++)
        {
            Advance(zone);
        }

        Assert.True(zone.TryGetEntity(1, out var ana));
        Assert.Equal(npc, ana.TargetId);
        Assert.DoesNotContain(_sessions.Sends.Select(s => s.Message).OfType<EntityDamaged>(), d => d.TargetId == npc);
        Assert.Contains(SkillRejectReason.InvalidTarget, Sent<SkillRejected>(1).Select(r => r.Reason));
        Assert.True(zone.TryGetEntityById(npc, out var info));
        Assert.Null(info.CurrentHp);
    }
}
