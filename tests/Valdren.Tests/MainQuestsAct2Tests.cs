using Valdren.Server.World;
using Valdren.Shared.Data;
using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// As missões do ato 2, "O Vau" (tarefa 8.4b), com os dados de
/// <c>data/</c>: as 6 missões encadeadas à <c>ferro-e-pedra</c> (as 4 da Capitã,
/// os juncos do Irmão Doran e o ferro da Olna, incorporados à cadeia na #222),
/// o Brask como objetivo <c>chefe</c>, a carta que cai dele, os alvos nas zonas
/// certas e o percurso do ato inteiro sem rede, nas zonas reais da Vila de
/// Tharn e do Vau do Tharn. Valores provisórios em
/// <c>docs/design/2026-12-03-valores-provisorios-cadeia-principal.md</c>.
/// </summary>
public class MainQuestsAct2Tests
{
    private const string Vila = QuestWalkthrough.Vila;
    private const string Vau = QuestWalkthrough.Vau;
    private const string Mareth = "mareth-ivenn";
    private const string Tobias = "velho-tobias";
    private const string Doran = "irmao-doran";
    private const string Olna = "olna-ferreira";
    private const string Brask = "brask-o-meio-nome";
    private const string Raider = "saqueador";
    private const string Archer = "saqueador-arqueiro";
    private const string Letter = "carta-de-brask";
    private const string Camp = "acampamento-do-vau";
    private const string Reed = "junco-do-vau";
    private const string Iron = "ferro-saqueado";

    /// <summary>As 5 missões do ato 1, já concluídas no começo do percurso.</summary>
    private static readonly string[] Act1 =
        ["chegada-a-tharn", "coelhos-dos-pastos", "erva-para-o-templo", "a-carroca-roubada", "ferro-e-pedra"];

    /// <summary>As 6 missões, na ordem do ato: quem dá, quem recebe, nível mínimo e experiência.</summary>
    private static readonly (string Id, string Giver, string Receiver, int MinLevel, long Experience)[] Act =
    [
        ("olhos-sobre-o-vau", Mareth, Mareth, 4, 500),
        ("juncos-do-vau", Doran, Doran, 4, 600),
        ("ferro-roubado", Olna, Olna, 5, 800),
        ("o-acampamento-do-vau", Mareth, Mareth, 5, 1000),
        ("o-meio-nome", Mareth, Mareth, 5, 1400),
        ("as-marcas-da-carta", Mareth, Tobias, 5, 950),
    ];

    private static QuestData Quest(string id)
    {
        Assert.True(TestGameData.Real.TryGetQuest(id, out var quest), $"Missão '{id}' fora de data/quests.json.");
        return quest;
    }

    // Dados

    [Fact]
    public void Act2_HasTheSixQuestsChainedAfterTheLastOfAct1()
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
            if (id == "o-meio-nome")
            {
                // A carta volta ao jogador para ser levada ao Tobias (#131).
                Assert.Equal([new QuestRewardItemData(Letter, 1)], quest.RewardsOrNone.Items);
            }
            else
            {
                Assert.Empty(quest.RewardsOrNone.Items);
            }
        }

        Assert.Equal(5250, Act.Sum(a => a.Experience));
    }

    [Fact]
    public void Act2_ObjectivesUseGoToDefeatBossCollectAndTalk()
    {
        Assert.Equal(
            [new QuestObjectiveData(QuestObjectiveType.GoTo, LocalId: Camp)],
            Quest("olhos-sobre-o-vau").Objectives);
        Assert.Equal(
            [new QuestObjectiveData(QuestObjectiveType.Collect, ItemId: Reed, Count: 5)],
            Quest("juncos-do-vau").Objectives);

        var iron = Assert.Single(Quest("ferro-roubado").Objectives);
        Assert.Equal((QuestObjectiveType.Collect, Iron, 5), (iron.Type, iron.ItemId, iron.Count));
        Assert.Equal(
            [(Raider, 50), (Archer, 50)],
            iron.DropsOrEmpty.Select(d => (d.MonsterId, d.ChancePercent)));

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

        var marks = Quest("as-marcas-da-carta").Objectives;
        Assert.Equal(2, marks.Count);
        Assert.Equal(new QuestObjectiveData(QuestObjectiveType.Talk, NpcId: Tobias), marks[0]);
        Assert.Equal((QuestObjectiveType.Collect, Letter, 1), (marks[1].Type, marks[1].ItemId, marks[1].Count));
        var recovery = Assert.Single(marks[1].DropsOrEmpty);
        Assert.Equal((Brask, 100), (recovery.MonsterId, recovery.ChancePercent));

        Assert.Equal(
            [QuestObjectiveType.Talk, QuestObjectiveType.Defeat, QuestObjectiveType.Collect, QuestObjectiveType.GoTo, QuestObjectiveType.Boss],
            Act.SelectMany(a => Quest(a.Id).Objectives).Select(o => o.Type).Distinct().Order());

        Assert.True(TestGameData.Real.TryGetMonster(Brask, out var boss));
        Assert.True(boss.Boss);
    }

    /// <summary>
    /// A carta é item de missão não empilhável, coletada pela
    /// <c>o-meio-nome</c> e pela <c>as-marcas-da-carta</c> e recompensa só
    /// da <c>o-meio-nome</c> (#131).
    /// </summary>
    [Fact]
    public void Act2_TheLetterIsCollectedByTheChainAndRewardedOnlyByTheMiddleName()
    {
        Assert.True(TestGameData.Real.TryGetItem(Letter, out var item));
        Assert.Equal(("Carta de Brask", ItemType.Quest, false, 1), (item.Name, item.Type, item.Stackable, item.MaxStack));

        Assert.Equal(
            ["o-meio-nome", "as-marcas-da-carta"],
            TestGameData.Real.Quests
                .Where(q => q.Objectives.Any(o => o.Type == QuestObjectiveType.Collect && o.ItemId == Letter))
                .Select(q => q.Id));
        Assert.Equal(
            ["o-meio-nome"],
            TestGameData.Real.Quests
                .Where(q => q.RewardsOrNone.Items.Any(i => i.ItemId == Letter))
                .Select(q => q.Id));
    }

    [Fact]
    public void Act2_TobiasKeepsTheLetter()
    {
        var marks = Quest("as-marcas-da-carta");

        Assert.DoesNotContain("Leve a carta de volta", marks.CompletionText, StringComparison.Ordinal);
        Assert.Contains("Deixe a carta comigo.", marks.CompletionText, StringComparison.Ordinal);
    }

    /// <summary>
    /// O alvo de cada objetivo está na zona certa: o local, os saqueadores, os
    /// arqueiros, o Brask e os juncos no Vau; a Capitã, o Doran, a Olna e o
    /// Tobias na Vila.
    /// </summary>
    [Fact]
    public void Act2_ObjectiveTargetsAreInTheRightZone()
    {
        var vila = QuestWalkthrough.Map(Vila).Points;
        var vau = QuestWalkthrough.Map(Vau).Points;

        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Mareth);
        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Tobias);
        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Doran);
        Assert.Contains(vila, p => p.Type == ZonePointType.Npc && p.Id == Olna);
        Assert.Equal(4, vau.Count(p => p.Type == ZonePointType.Gather && p.Id == Reed));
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
        Assert.Equal(DialogActionIds.Close, StartOf(Doran).Choices[^1].ActionId);
        Assert.Equal(DialogActionIds.Close, StartOf(Olna).Choices[^1].ActionId);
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
    /// entrega as 6 missões em ordem, com os dados reais e as zonas reais da
    /// Vila e do Vau. No fim tem as 11 missões concluídas, nenhuma ativa e
    /// nenhuma carta no inventário.
    /// </summary>
    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void Act2_Walkthrough_EndsWithTheTobiasReadingTheMarks(string classId)
    {
        // Nível 20: sem regeneração, o mago de nível 10 não aguenta os 12 abates
        // seguidos do acampamento (os saqueadores e arqueiros vêm em grupo). Com
        // os juncos e o ferro da Olna antes do acampamento (#222), são 6 abates
        // de saqueador a mais no Vau e muda a ordem em que eles são enfrentados:
        // no nível 15 o mago morre no acampamento.
        var run = new QuestWalkthrough(classId, [Vila, Vau], new QuestLog(completed: Act1), level: 20);

        // 6. Olhos sobre o Vau: chegar ao canto da paliçada.
        run.Choose(Mareth, "Para onde os saqueadores levam as pedras?");
        Assert.True(run.Log.IsActive("olhos-sobre-o-vau"));
        run.GoToVau();
        run.WalkIntoLocal(Vau, Camp);
        run.GoToVila();
        run.Choose(Mareth, "Vi o acampamento do Vau.");

        // 7. Juncos do Vau: 5 feixes do vau raso, para o Doran. São 4 pontos
        // de coleta: o quinto feixe espera um deles reaparecer.
        run.Choose(Doran, "Como preparo o templo para o ataque?");
        run.GoToVau();
        for (var i = 0; i < 4; i++)
        {
            run.Gather(Reed);
        }

        WaitForGatherRespawn(run, run.GoToVau, Raider);
        run.Gather(Reed);
        Assert.Equal(5, run.Inventory.CountOf(Reed));
        run.GoToVila();
        run.Choose(Doran, "Trouxe os juncos do vau.");
        Assert.Equal(0, run.Inventory.CountOf(Reed));

        // 8. Ferro Roubado: 5 pedaços de ferro, que caem dos saqueadores, para a Olna.
        run.Heal();
        run.Choose(Olna, "Posso arranjar ferro?");
        run.GoToVau();
        for (var i = 0; i < 20 && run.Inventory.CountOf(Iron) < 5; i++)
        {
            run.Kill(Raider);
        }

        Assert.Equal(5, run.Inventory.CountOf(Iron));
        run.GoToVila();
        run.Choose(Olna, "Trouxe o ferro dos saqueadores.");
        Assert.Equal(0, run.Inventory.CountOf(Iron));

        // 9. O Acampamento do Vau: 8 saqueadores e 4 arqueiros. Antes, a
        // espera na Vila deixa reaparecer (45 s nos dados) os saqueadores
        // abatidos pelo ferro.
        WaitInTheVillage(run, 45);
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

        // 10. Brask, o Meio-Nome: o chefe e a carta que cai dele. Desde a #148 o
        // Brask fica no pátio do acampamento, perto dos pontos de dentro, e os
        // saqueadores que reaparecem ali entram na luta: o personagem se cura
        // com o Irmão Doran antes de ir.
        run.Heal();
        run.Choose(Mareth, "É hora de enfrentar Brask?");
        run.GoToVau();
        Assert.Equal(0, run.Inventory.CountOf(Letter));
        run.Kill(Brask);
        Assert.Equal(1, run.Inventory.CountOf(Letter));
        Assert.True(run.Log.TryGetProgress("o-meio-nome", out var boss));
        Assert.Equal([1, 1], boss);
        run.GoToVila();
        run.Choose(Mareth, "Brask caiu. Ele levava isto.");

        // A Capitã lê a carta e a devolve.
        Assert.Equal(1, run.Inventory.CountOf(Letter));

        // 11. As Marcas da Carta: a Capitã manda mostrar a carta ao Tobias. O
        // coletar já vem completo pelo inventário; a carta fica com o Tobias.
        run.Choose(Mareth, "O que fazemos com a carta?");
        Assert.True(run.Log.TryGetProgress("as-marcas-da-carta", out var marks));
        Assert.Equal([0, 1], marks);
        run.Choose(Tobias, "A Capitã mandou mostrar esta carta.");

        Assert.Equal(
            Act1.Concat(Act.Select(a => a.Id)).Order(StringComparer.Ordinal),
            run.Log.CompletedIds.Order(StringComparer.Ordinal));
        Assert.Equal(0, run.Log.ActiveCount);
        Assert.Equal(0, run.Inventory.CountOf(Letter));

        // As recompensas, na ordem das entregas: a carta só na o-meio-nome.
        Assert.Equal(Act.Select(a => (a.Id, a.Experience)), run.Rewards.Select(r => (r.QuestId, r.Experience)));
        Assert.Equal(
            Act.Select(a => a.Id == "o-meio-nome" ? 1 : 0),
            run.Rewards.Select(r => r.Items.Count(i => i.ItemId == Letter)));
        Assert.All(run.Rewards.Where(r => r.QuestId != "o-meio-nome"), r => Assert.Empty(r.Items));
    }

    /// <summary>
    /// Espera pelo menos os segundos dados na Vila, pedindo a cura do Irmão
    /// Doran até passar o tempo (cada cura espera o fim do estado em combate);
    /// termina com vida e mana cheias. As outras zonas só andam quando o
    /// personagem volta a elas.
    /// </summary>
    internal static void WaitInTheVillage(QuestWalkthrough run, int seconds)
    {
        run.GoToVila();
        var each = (ZoneOptions.DefaultCombatTimeoutMs + 1000) / 1000;
        for (var waited = 0; waited < seconds; waited += each)
        {
            run.Heal();
        }
    }

    /// <summary>
    /// Espera os pontos de coleta reaparecerem (30 s nos dados): espera na
    /// Vila, volta à zona e abate um monstro dela, o que faz a zona andar e
    /// repor os pontos.
    /// </summary>
    internal static void WaitForGatherRespawn(QuestWalkthrough run, Action backToZone, string monsterId)
    {
        WaitInTheVillage(run, 30);
        backToZone();
        run.Kill(monsterId);
    }

    /// <summary>
    /// Quem abandona a <c>as-marcas-da-carta</c> perde a carta (o abandono
    /// tira os itens de <c>coletar</c>) e, como a <c>o-meio-nome</c> não se
    /// repete, recupera a carta derrubando o Brask de novo com a missão aceita.
    /// </summary>
    [Fact]
    public void Act2_AbandoningTheMarks_TheBraskDropsTheLetterAgain()
    {
        string[] done = [.. Act1, "olhos-sobre-o-vau", "juncos-do-vau", "ferro-roubado", "o-acampamento-do-vau", "o-meio-nome"];
        var run = new QuestWalkthrough("dk", [Vila, Vau], new QuestLog(completed: done), level: 15);
        Assert.True(run.Inventory.TryAdd(Letter, 1).Success);

        run.Choose(Mareth, "O que fazemos com a carta?");
        Assert.True(run.Log.TryGetProgress("as-marcas-da-carta", out var before));
        Assert.Equal([0, 1], before);

        run.Abandon("as-marcas-da-carta");
        Assert.Equal(0, run.Inventory.CountOf(Letter));

        run.Choose(Mareth, "O que fazemos com a carta?");
        Assert.True(run.Log.TryGetProgress("as-marcas-da-carta", out var again));
        Assert.Equal([0, 0], again);

        run.GoToVau();
        run.Kill(Brask);
        Assert.Equal(1, run.Inventory.CountOf(Letter));
        Assert.True(run.Log.TryGetProgress("as-marcas-da-carta", out var recovered));
        Assert.Equal([0, 1], recovered);

        run.GoToVila();
        run.Choose(Tobias, "A Capitã mandou mostrar esta carta.");

        Assert.True(run.Log.IsCompleted("as-marcas-da-carta"));
        Assert.Equal(0, run.Log.ActiveCount);
        Assert.Equal(0, run.Inventory.CountOf(Letter));
    }
}
