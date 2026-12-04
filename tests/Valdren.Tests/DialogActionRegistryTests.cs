using Valdren.Server.World;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// O registro de ações de diálogo do servidor cobre exatamente os ids que o
/// carregador aceita em <c>action</c> (<see cref="DialogActionIds.All"/>).
/// </summary>
public class DialogActionRegistryTests
{
    [Fact]
    public void Default_CoversExactlyTheKnownActionIds()
    {
        Assert.Equal(DialogActionIds.All.Order(StringComparer.Ordinal), DialogActionRegistry.Default.Ids);
    }

    [Fact]
    public void KnownIds_AreTheFiveActions()
    {
        Assert.Equal(["fechar", "ensinar-skill", "aceitar_missao", "entregar_missao", "curar"], DialogActionIds.All);
        Assert.Equal("fechar", DialogActionIds.Close);
        Assert.Equal("ensinar-skill", DialogActionIds.TeachSkill);
        Assert.Equal("aceitar_missao", DialogActionIds.AcceptQuest);
        Assert.Equal("entregar_missao", DialogActionIds.DeliverQuest);
        Assert.Equal("curar", DialogActionIds.Heal);
        Assert.Equal(5, DialogActionRegistry.Default.Ids.Count);
    }

    [Fact]
    public void Curar_PlayerOutsideTheZone_IsIgnoredAndKeepsTheDialog()
    {
        Assert.True(DialogActionRegistry.Default.TryGet(DialogActionIds.Heal, out var heal));
        var sessions = new RecordingSessionControl();
        var zone = new Zone("zona", ZoneGrid(), 0, 0, new FakeClock(), sessions);
        var choice = new DialogChoiceData("Cuide dos meus ferimentos.", ActionId: DialogActionIds.Heal);

        Assert.False(heal(new DialogActionContext(zone, 1, 2, choice)));
        Assert.Empty(sessions.Sends);
    }

    [Theory]
    [InlineData(DialogActionIds.AcceptQuest)]
    [InlineData(DialogActionIds.DeliverQuest)]
    public void QuestActions_PlayerOutsideTheZone_AreIgnoredAndKeepTheDialog(string id)
    {
        Assert.True(DialogActionRegistry.Default.TryGet(id, out var action));
        var sessions = new RecordingSessionControl();
        var zone = new Zone("zona", ZoneGrid(), 0, 0, new FakeClock(), sessions);
        var choice = new DialogChoiceData("Missão.", ActionId: id, QuestId: "missao-teste");

        Assert.False(action(new DialogActionContext(zone, 1, 2, choice)));
        Assert.Empty(sessions.Sends);
    }

    [Fact]
    public void Fechar_ClosesTheDialog()
    {
        Assert.True(DialogActionRegistry.Default.TryGet(DialogActionIds.Close, out var close));
        var zone = new Zone("zona", ZoneGrid(), 0, 0, new FakeClock(), new RecordingSessionControl());

        Assert.True(close(new DialogActionContext(zone, 1, 2, new DialogChoiceData("Até logo.", ActionId: "fechar"))));
    }

    [Fact]
    public void EnsinarSkill_PlayerOutsideTheZone_IsIgnoredAndKeepsTheDialog()
    {
        Assert.True(DialogActionRegistry.Default.TryGet(DialogActionIds.TeachSkill, out var teach));
        var sessions = new RecordingSessionControl();
        var zone = new Zone("zona", ZoneGrid(), 0, 0, new FakeClock(), sessions);
        var choice = new DialogChoiceData("Aprender.", ActionId: DialogActionIds.TeachSkill, SkillId: "golpe-teste");

        Assert.False(teach(new DialogActionContext(zone, 1, 2, choice)));
        Assert.Empty(sessions.Sends);
    }

    [Theory]
    [InlineData("vender")]
    [InlineData("Fechar")]
    [InlineData(null)]
    public void UnknownId_IsNotFound(string? id)
    {
        Assert.False(DialogActionRegistry.Default.TryGet(id, out var action));
        Assert.Null(action);
    }

    private static Valdren.Shared.World.ZoneGrid ZoneGrid() => Valdren.Shared.World.ZoneGrid.FromRows(["..", ".."]);
}
