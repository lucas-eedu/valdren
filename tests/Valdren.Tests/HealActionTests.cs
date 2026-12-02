using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// A ação de diálogo <c>curar</c> pelo diálogo, sem rede (ver
/// <c>docs/tecnico/npcs-e-dialogos.md</c>). Dados de teste: um curandeiro com
/// a escolha <c>curar</c> no nó inicial; o tempo vem do <see cref="FakeClock"/>
/// e a rede é um <see cref="RecordingSessionControl"/>.
/// </summary>
public class HealActionTests
{
    private const string ZoneId = "zona-do-templo";
    private const int NpcX = 10;
    private const int NpcY = 10;

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();

    private static readonly DialogNodeData Start = new(
        "templo",
        "Deite ali e me deixe ver.",
        [
            new DialogChoiceData("Cuide dos meus ferimentos.", ActionId: DialogActionIds.Heal),
            new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
        ]);

    private Zone CreateZone() => Zone.FromMap(
        ZoneId,
        MonsterTestWorld.Map(
            MonsterTestWorld.Open(40, 20), [new ZonePoint(NpcX, NpcY, ZonePointType.Npc, "curandeiro")]),
        _clock,
        _sessions,
        random: new FixedCombatRandom(10),
        gameData: new GameData(
            TestSkills.Data.Classes,
            [],
            TestSkills.Data.Levels,
            TestSkills.Data.Skills,
            dialogs: [Start],
            npcs: [new NpcData("curandeiro", "Curandeiro de Teste", "templo")]),
        behaviorRandom: new FixedCombatRandom(0));

    /// <summary>Jogador ferido e com pouca mana; devolve as barras (a mesma instância da zona).</summary>
    private static PlayerCombatant Wounded(out Vitals vitals)
    {
        Assert.True(TestSkills.Data.TryGetClass("dk", out var cls));
        var stats = StatCalculator.Compute(cls, 1);
        vitals = Vitals.FromStats(stats, currentHp: 1, currentMp: 0);
        return new PlayerCombatant(1, stats, vitals, cls.BasicAttack, cls.Id);
    }

    private void Advance(Zone zone)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(50));
        zone.Step();
    }

    [Fact]
    public void Curar_OutOfCombat_FillsHpAndMpClosesTheDialogAndMarksTheStatus()
    {
        var zone = CreateZone();
        var npc = Assert.Single(zone.NpcEntityIds);
        zone.JoinAt(1, "Ana", 11, 10, Wounded(out var vitals));
        zone.Interact(1, npc);
        _sessions.Sends.Clear();

        zone.ChooseDialogOption(1, 0);

        Assert.Equal((vitals.MaxHp, vitals.MaxMp), (vitals.CurrentHp, vitals.CurrentMp));
        Assert.Equal(new IServerMessage[] { new DialogClosed(npc) }, _sessions.SentTo(1));
        Assert.False(zone.TryGetOpenDialog(1, out _));

        Advance(zone);
        Assert.Equal([1L], zone.StatusChangedSessions);

        Advance(zone);
        Assert.Empty(zone.StatusChangedSessions);
    }

    [Fact]
    public void Curar_InCombat_IsRejectedWithoutChangesAndKeepsTheDialog_ThenHealsOutOfCombat()
    {
        var zone = CreateZone();
        var npc = Assert.Single(zone.NpcEntityIds);
        zone.JoinAt(1, "Ana", 11, 10, Wounded(out var vitals));
        zone.Interact(1, npc);
        zone.SetInCombat(1, true);
        _sessions.Sends.Clear();

        zone.ChooseDialogOption(1, 0);

        Assert.Equal(
            new IServerMessage[] { new DialogRejected(DialogRejectReason.InCombat) },
            _sessions.SentTo(1));
        Assert.Equal((1, 0), (vitals.CurrentHp, vitals.CurrentMp));
        Assert.True(zone.TryGetOpenDialog(1, out var open));
        Assert.Equal(("templo", npc), (open.NodeId, open.NpcEntityId));

        Advance(zone);
        Assert.DoesNotContain(1L, zone.StatusChangedSessions);

        zone.SetInCombat(1, false);
        _sessions.Sends.Clear();
        zone.ChooseDialogOption(1, 0);

        Assert.Equal((vitals.MaxHp, vitals.MaxMp), (vitals.CurrentHp, vitals.CurrentMp));
        Assert.Equal(new IServerMessage[] { new DialogClosed(npc) }, _sessions.SentTo(1));
    }
}
