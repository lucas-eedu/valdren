using Valdren.Shared.Data;
using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// As missões principais do ato 2, "O Vau" (tarefa 8.4b), com os dados de
/// <c>data/</c>: as 4 missões encadeadas à <c>ferro-e-pedra</c>, o Brask como
/// objetivo <c>chefe</c>, a carta que cai dele, os alvos nas zonas certas e o
/// percurso do ato inteiro sem rede, nas zonas reais da Vila de Tharn e do Vau
/// do Tharn. Valores provisórios em
/// <c>docs/design/2026-12-02-valores-provisorios-missoes-ato-2.md</c>.
/// </summary>
public class MainQuestsAct2Tests
{
    private const string Vila = QuestWalkthrough.Vila;
    private const string Vau = QuestWalkthrough.Vau;
    private const string Mareth = "mareth-ivenn";
    private const string Tobias = "velho-tobias";
    private const string Brask = "brask-o-meio-nome";
    private const string Raider = "saqueador";
    private const string Archer = "saqueador-arqueiro";
    private const string Letter = "carta-de-brask";
    private const string Camp = "acampamento-do-vau";

    /// <summary>As 4 principais do ato 1, já concluídas no começo do percurso.</summary>
    private static readonly string[] Act1 = ["chegada-a-tharn", "coelhos-dos-pastos", "a-carroca-roubada", "ferro-e-pedra"];

    /// <summary>As 4 principais, na ordem do ato: quem dá, quem recebe, nível mínimo e experiência.</summary>
    private static readonly (string Id, string Giver, string Receiver, int MinLevel, long Experience)[] Act =
    [
        ("olhos-sobre-o-vau", Mareth, Mareth, 4, 500),
        ("o-acampamento-do-vau", Mareth, Mareth, 4, 960),
        ("o-meio-nome", Mareth, Mareth, 5, 1400),
        ("as-marcas-da-carta", Mareth, Tobias, 5, 900),
    ];

    private static QuestData Quest(string id)
    {
        Assert.True(TestGameData.Real.TryGetQuest(id, out var quest), $"Missão '{id}' fora de data/quests.json.");
        return quest;
    }

    // Dados

    [Fact]
    public void Act2_HasTheFourMainQuestsChainedAfterTheLastOfAct1()
    {
        var main = TestGameData.Real.Quests.Where(q => q.Category == QuestCategory.Main).ToArray();

        Assert.Equal(Act1.Concat(Act.Select(a => a.Id)), main.Take(Act1.Length + Act.Length).Select(q => q.Id));
        var act = main.Skip(Act1.Length).ToArray();
        Assert.Equal(["ferro-e-pedra"], act[0].RequiredQuests);
        for (var i = 1; i < act.Length; i++)
        {
            Assert.Equal([act[i - 1].Id], act[i].RequiredQuests);
        }
    }

    [Fact]
    public void Act2_TextsGiversLevelsAndExperience()
    {
        foreach (var (id, giver, receiver, minLevel, experience) in Act)
        {
            var quest = Quest(id);
            Assert.False(string.IsNullOrWhiteSpace(quest.Name), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.OfferText), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.ProgressText), id);
            Assert.False(string.IsNullOrWhiteSpace(quest.CompletionText), id);
            Assert.Equal((giver, receiver), (quest.GiverNpcId, quest.ReceiverNpcId));
            Assert.Equal(minLevel, quest.MinLevel);
            Assert.InRange(quest.MinLevel, 4, 7);
            Assert.Equal(experience, quest.RewardsOrNone.Experience);
            Assert.Empty(quest.RewardsOrNone.Items);
        }

        Assert.Equal(3760, Act.Sum(a => a.Experience));
    }

    [Fact]
    public void Act2_ObjectivesUseGoToDefeatBossCollectAndTalk()
    {
        Assert.Equal(
            [new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: Camp)],
            Quest("olhos-sobre-o-vau").Objectives);
        Assert.Equal(
            [
                new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: Raider, Count: 8),
                new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: Archer, Count: 4),
            ],
            Quest("o-acampamento-do-vau").Objectives);

        var brask = Quest("o-meio-nome").Objectives;
        Assert.Equal(2, brask.Count);
        Assert.Equal(new QuestObjectiveData(QuestObjectiveType.Boss, MonsterId: Brask), brask[0]);
        Assert.Equal((QuestObjectiveType.Collect, Letter, 1), (brask[1].Type, brask[1].ItemId, brask[1].Count));
        var drop = Assert.Single(brask[1].DropsOrEmpty);
        Assert.Equal((Brask, 100), (drop.MonsterId, drop.ChancePercent));

        Assert.Equal(
            [new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: Tobias)],
            Quest("as-marcas-da-carta").Objectives);

        Assert.Equal(
            [QuestObjectiveType.Talk, QuestObjectiveType.Defeat, QuestObjectiveType.Collect, QuestObjectiveType.GoTo, QuestObjectiveType.Boss],
            Act.SelectMany(a => Quest(a.Id).Objectives).Select(o => o.Type).Distinct().Order());

        Assert.True(TestGameData.Real.TryGetMonster(Brask, out var boss));
        Assert.True(boss.Boss);
    }

    /// <summary>
    /// A carta é item de missão não empilhável, coletada só pela
    /// <c>o-meio-nome</c> e recompensa de nenhuma missão.
    /// </summary>
    [Fact]
    public void Act2_TheLetterIsAQuestItemOfASingleQuest()
    {
        Assert.True(TestGameData.Real.TryGetItem(Letter, out var item));
        Assert.Equal(("Carta de Brask", ItemType.Quest, false, 1), (item.Name, item.Type, item.Stackable, item.MaxStack));

        Assert.Equal(
            ["o-meio-nome"],
            TestGameData.Real.Quests
                .Where(q => q.Objectives.Any(o => o.Type == QuestObjectiveType.Collect && o.ItemId == Letter))
                .Select(q => q.Id));
        Assert.DoesNotContain(TestGameData.Real.Quests.SelectMany(q => q.RewardsOrNone.Items), i => i.ItemId == Letter);
    }

    /// <summary>
    /// O alvo de cada objetivo está na zona certa: o local, os saqueadores, os
    /// arqueiros e o Brask no Vau; a Capitã e o Tobias na Vila.
    /// </summary>
    [Fact]
    public void Act2_ObjectiveTargetsAreInTheRightZone()
    {
        var vila = QuestWalkthrough.Map(Vila).Points;
        var vau = QuestWalkthrough.Map(Vau).Points;

        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Mareth);
        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Tobias);
        Assert.Single(vau, p => p.Type == ZonePointType.Local && p.Id == Camp);
        Assert.Contains(vau, p => p.Type == ZonePointType.Monster && p.Id == Raider);
        Assert.Contains(vau, p => p.Type == ZonePointType.Monster && p.Id == Archer);
        Assert.Single(vau, p => p.Type == ZonePointType.Monster && p.Id == Brask);
    }

    /// <summary>
    /// Aceitar fica no nó inicial de quem dá; entregar, no de quem recebe;
    /// o "Até logo." continua a última escolha dos dois nós.
    /// </summary>
    [Fact]
    public void Act2_AcceptInTheGiverStartNode_DeliverInTheReceiverStartNode()
    {
        DialogNodeData StartOf(string npcId)
        {
            Assert.True(TestGameData.Real.TryGetNpc(npcId, out var npc), npcId);
            Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var start), npc.DialogId);
            return start;
        }

        foreach (var (id, giver, receiver, _, _) in Act)
        {
            Assert.Single(StartOf(giver).Choices, c => c.ActionId == DialogActionIds.AcceptQuest && c.QuestId == id);
            Assert.Single(StartOf(receiver).Choices, c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
            Assert.Single(TestGameData.Real.Dialogs.SelectMany(d => d.Choices), c => c.ActionId == DialogActionIds.DeliverQuest && c.QuestId == id);
        }

        Assert.Equal(DialogActionIds.Close, StartOf(Mareth).Choices[^1].ActionId);
        Assert.Equal(DialogActionIds.Close, StartOf(Tobias).Choices[^1].ActionId);
    }

    /// <summary>
    /// Os textos plantam a pergunta de quem paga pelas pedras e não a
    /// respondem: a carta não diz quem paga, o Tobias não sabe, e nada aponta
    /// o culto nem o Arauto (que são do ato 3).
    /// </summary>
    [Fact]
    public void Act2_TextsAskWhoPaysForTheStones_WithoutAnswering()
    {
        var letter = Quest("o-meio-nome");
        var marks = Quest("as-marcas-da-carta");

        Assert.Contains("Não diz quem paga", letter.CompletionText);
        Assert.Contains("Quem, eu não sei.", marks.CompletionText);
        Assert.Contains("torre de vigia das colinas", marks.CompletionText);
        Assert.Contains("Noite das Cinzas", marks.CompletionText);

        foreach (var id in Act.Select(a => a.Id))
        {
            var quest = Quest(id);
            foreach (var text in new[] { quest.OfferText, quest.ProgressText, quest.CompletionText })
            {
                Assert.DoesNotContain("culto", text, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("Arauto", text, StringComparison.Ordinal);
                Assert.DoesNotContain("coroa", text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    // Percurso do ato, sem rede

    /// <summary>
    /// Um personagem de cada classe que já concluiu o ato 1 aceita, cumpre e
    /// entrega as 4 missões em ordem, com os dados reais e as zonas reais da
    /// Vila e do Vau. No fim tem as 8 principais concluídas, nenhuma ativa e
    /// nenhuma carta no inventário.
    /// </summary>
    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void Act2_Walkthrough_EndsWithTheTobiasReadingTheMarks(string classId)
    {
        // Nível 15: sem regeneração, o mago de nível 10 não aguenta os 12 abates
        // seguidos do acampamento (os saqueadores e arqueiros vêm em grupo).
        var run = new QuestWalkthrough(classId, [Vila, Vau], new QuestLog(completed: Act1), level: 15);

        // 5. Olhos sobre o Vau: chegar ao canto da paliçada.
        run.Choose(Mareth, "Para onde os saqueadores levam as pedras?");
        Assert.True(run.Log.IsActive("olhos-sobre-o-vau"));
        run.GoToVau();
        run.WalkIntoLocal(Vau, Camp);
        run.GoToVila();
        run.Choose(Mareth, "Vi o acampamento do Vau.");

        // 6. O Acampamento do Vau: 8 saqueadores e 4 arqueiros.
        run.Choose(Mareth, "Como tomamos o acampamento?");
        run.GoToVau();
        for (var i = 0; i < 8; i++)
        {
            run.Kill(Raider);
        }

        for (var i = 0; i < 4; i++)
        {
            run.Kill(Archer);
        }

        Assert.True(run.Log.TryGetProgress("o-acampamento-do-vau", out var camp));
        Assert.Equal([8, 4], camp);
        run.GoToVila();
        run.Choose(Mareth, "O acampamento está mais fraco.");

        // 7. Brask, o Meio-Nome: o chefe e a carta que cai dele.
        run.Choose(Mareth, "É hora de enfrentar Brask?");
        run.GoToVau();
        Assert.Equal(0, run.Inventory.CountOf(Letter));
        run.Kill(Brask);
        Assert.Equal(1, run.Inventory.CountOf(Letter));
        Assert.True(run.Log.TryGetProgress("o-meio-nome", out var boss));
        Assert.Equal([1, 1], boss);
        run.GoToVila();
        run.Choose(Mareth, "Brask caiu. Ele levava isto.");

        // 8. As Marcas da Carta: a Capitã manda mostrar a carta ao Tobias.
        run.Choose(Mareth, "O que fazemos com a carta?");
        run.Choose(Tobias, "A Capitã mandou mostrar esta carta.");

        Assert.Equal(
            Act1.Concat(Act.Select(a => a.Id)).Order(StringComparer.Ordinal),
            run.Log.CompletedIds.Order(StringComparer.Ordinal));
        Assert.Equal(0, run.Log.ActiveCount);
        Assert.Equal(0, run.Inventory.CountOf(Letter));

        // As recompensas, na ordem das entregas: só experiência.
        Assert.Equal(Act.Select(a => (a.Id, a.Experience)), run.Rewards.Select(r => (r.QuestId, r.Experience)));
        Assert.All(run.Rewards, r => Assert.Empty(r.Items));
    }
}
