using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Ordem das escolhas em <c>data/dialogs.json</c> para a tecla F, que escolhe
/// a primeira opção visível (#227): a primeira é sempre aceitar, entregar ou
/// continuar, e o F repetido termina a conversa.
/// </summary>
public class DialogKeyOrderContentTests
{
    [Fact]
    public void EveryNode_PutsTheQuestChoicesFirst()
    {
        Assert.NotEmpty(TestGameData.Real.Dialogs);
        Assert.All(TestGameData.Real.Dialogs, node =>
        {
            var firstWithoutQuest = node.Choices.ToList().FindIndex(c => c.QuestId is null);
            var lastWithQuest = node.Choices.ToList().FindLastIndex(c => c.QuestId is not null);
            Assert.True(
                lastWithQuest < 0 || firstWithoutQuest < 0 || lastWithQuest < firstWithoutQuest,
                $"{node.Id}: escolha de missão depois de uma sem missão.");
        });
    }

    [Fact]
    public void EveryNodeWithAQuest_StartsWithAcceptOrDeliver()
    {
        var withQuest = TestGameData.Real.Dialogs.Where(d => d.Choices.Any(c => c.QuestId is not null)).ToList();
        Assert.NotEmpty(withQuest);
        Assert.All(withQuest, node => Assert.Contains(
            node.Choices[0].ActionId,
            new[] { DialogActionIds.AcceptQuest, DialogActionIds.DeliverQuest }));
    }

    [Fact]
    public void EveryStartNode_EndsWithClose()
    {
        Assert.NotEmpty(TestGameData.Real.Npcs);
        Assert.All(TestGameData.Real.Npcs, npc =>
        {
            Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var start), npc.Id);
            Assert.Equal(DialogActionIds.Close, start.Choices[^1].ActionId);
        });
    }

    [Fact]
    public void FollowingTheFirstUnconditionalChoice_EndsInAnActionWithoutRepeatingANode()
    {
        Assert.All(TestGameData.Real.Npcs, npc =>
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var nodeId = npc.DialogId;
            while (true)
            {
                Assert.True(visited.Add(nodeId), $"{npc.Id}: o F repetido volta ao nó {nodeId}.");
                Assert.True(TestGameData.Real.TryGetDialog(nodeId, out var node), nodeId);
                var first = node.Choices.FirstOrDefault(c => !c.HasCondition);
                Assert.True(first is not null, $"{npc.Id}: nó {nodeId} sem escolha sem condição.");
                if (first.NextNodeId is null)
                {
                    Assert.False(string.IsNullOrEmpty(first.ActionId), $"{npc.Id}: nó {nodeId} termina sem ação.");
                    break;
                }

                nodeId = first.NextNodeId;
            }
        });
    }

    [Fact]
    public void ConversationNodes_PutByeBeforeBack()
    {
        var startIds = TestGameData.Real.Npcs.Select(n => n.DialogId).ToHashSet(StringComparer.Ordinal);
        var conversation = TestGameData.Real.Dialogs
            .Where(d => !startIds.Contains(d.Id) && d.Choices.Any(c => c.Text == "Voltar."))
            .ToList();
        Assert.NotEmpty(conversation);
        Assert.All(conversation, node =>
        {
            var bye = node.Choices.ToList().FindIndex(c => c.ActionId == DialogActionIds.Close);
            var back = node.Choices.ToList().FindIndex(c => c.Text == "Voltar.");
            Assert.True(bye >= 0 && bye < back, $"{node.Id}: \"Até logo.\" precisa vir antes de \"Voltar.\".");
        });
    }
}
