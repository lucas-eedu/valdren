using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Conteúdo dos arquivos reais de <c>data/</c>: as classes da tabela
/// **decidida** de <c>docs/design/2026-11-30-base-do-jogo.md</c> e os monstros
/// dos Pastos do Moinho de <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>.
/// </summary>
public class GameDataContentTests
{
    [Fact]
    public void RealDataFiles_LoadWithoutErrors()
    {
        var result = GameDataLoader.LoadDirectory(TestGameData.DataDir);

        Assert.True(result.Success, string.Join(Environment.NewLine, result.Errors));
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void RealDataFiles_AreMarkedProvisional()
    {
        foreach (var file in new[]
        {
            "classes.json", "monsters.json", "levels.json", "skills.json", "items.json", "dialogs.json", "npcs.json",
            "quests.json",
        })
        {
            var text = File.ReadAllText(Path.Combine(TestGameData.DataDir, file));
            using var document = System.Text.Json.JsonDocument.Parse(text);
            Assert.True(document.RootElement.GetProperty("provisorio").GetBoolean(), file);
        }
    }

    /// <summary>
    /// As 12 skills do primeiro entregável (tarefa 4.2), com os valores provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-skills.md</c>.
    /// </summary>
    [Fact]
    public void Skills_AreTheTwelveOfTheFirstDeliverable()
    {
        Assert.Equal(
            new[]
            {
                "talho-firme", "postura-de-muralha", "pancada-de-escudo",
                "flecha-certeira", "disparo-rasteiro", "flecha-rompe-guarda",
                "seta-de-brasa", "circulo-de-brasas", "geada-rasteira",
                "toque-de-alivio", "lampejo-do-cetro", "guarda-partilhada",
            },
            TestGameData.Real.Skills.Select(s => s.Id));
    }

    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void Skills_EachClassHasOneSkillAtLevels1_5_10(string classId)
    {
        var levels = TestGameData.Real.Skills
            .Where(s => s.ClassId == classId)
            .Select(s => s.RequiredLevel)
            .Order()
            .ToArray();

        Assert.Equal(new[] { 1, 5, 10 }, levels);
    }

    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void UnlockedSkills_AtLevel10_AreTheThreeOfTheClass(string classId)
    {
        var ofClass = TestGameData.Real.Skills.Where(s => s.ClassId == classId).ToArray();

        Assert.Equal(ofClass, TestGameData.Real.UnlockedSkills(classId, 10));
        var atLevel4 = Assert.Single(TestGameData.Real.UnlockedSkills(classId, 4));
        Assert.Equal(1, atLevel4.RequiredLevel);
        Assert.Equal(classId, atLevel4.ClassId);
    }

    /// <summary>
    /// A Capitã Mareth Ivenn (NPC e nome decididos em
    /// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>), com o diálogo
    /// provisório de <c>docs/design/2026-12-02-valores-provisorios-npcs-e-dialogos.md</c>.
    /// </summary>
    [Fact]
    public void Npcs_MarethIvenn_HasTheWelcomeDialog()
    {
        Assert.True(TestGameData.Real.TryGetNpc("mareth-ivenn", out var npc));
        Assert.Equal(new NpcData("mareth-ivenn", "Capitã Mareth Ivenn", "mareth-boas-vindas"), npc);

        Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var welcome));
        Assert.StartsWith("Mais uma leva de Desbravadores.", welcome.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("O que aconteceu com este lugar?", NextNodeId: "mareth-sobre-tharn"),
                new DialogChoiceData("Estou pronto para servir.", NextNodeId: "mareth-pronto"),
                new DialogChoiceData(
                    "Há trabalho nos pastos?", ActionId: DialogActionIds.AcceptQuest, QuestId: "coelhos-dos-pastos"),
                new DialogChoiceData(
                    "Os coelhos foram abatidos.", ActionId: DialogActionIds.DeliverQuest, QuestId: "coelhos-dos-pastos"),
                new DialogChoiceData("Quem são os Desbravadores?", NextNodeId: "mareth-desbravadores"),
                new DialogChoiceData("Do que o posto precisa?", NextNodeId: "mareth-suprimentos"),
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
            },
            welcome.Choices);

        Assert.True(TestGameData.Real.TryGetDialog("mareth-pronto", out var ready));
        Assert.Equal(
            "Servir é fazer o que é pedido, quando é pedido. Quando eu tiver trabalho para você, vai saber.",
            ready.Text);

        Assert.True(TestGameData.Real.TryGetDialog("mareth-desbravadores", out var pathfinders));
        Assert.StartsWith("A Regência governa do sul o que restou do reino", pathfinders.Text);
        Assert.Contains("Vocês são os Desbravadores.", pathfinders.Text);

        Assert.True(TestGameData.Real.TryGetDialog("mareth-suprimentos", out var supplies));
        Assert.StartsWith("Comida e madeira.", supplies.Text);
        Assert.Contains("Os saqueadores atacam as carroças no caminho.", supplies.Text);

        foreach (var id in new[] { "mareth-sobre-tharn", "mareth-pronto", "mareth-desbravadores", "mareth-suprimentos" })
        {
            Assert.True(TestGameData.Real.TryGetDialog(id, out var node), id);
            Assert.Equal(
                new[]
                {
                    new DialogChoiceData("Voltar.", NextNodeId: "mareth-boas-vindas"),
                    new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
                },
                node.Choices);
        }

        Assert.Equal(
            ["mareth-boas-vindas", "mareth-sobre-tharn", "mareth-pronto"],
            TestGameData.Real.Dialogs.Select(d => d.Id).Take(3));
        var captainNodes = new[]
        {
            "mareth-boas-vindas", "mareth-sobre-tharn", "mareth-pronto", "mareth-desbravadores", "mareth-suprimentos",
        };
        Assert.All(
            TestGameData.Real.Dialogs.Where(d => captainNodes.Contains(d.Id)).SelectMany(d => d.Choices),
            c => Assert.Equal(c.QuestId is not null, c.HasCondition));
    }

    /// <summary>
    /// A missão de exemplo de <c>docs/design/2026-12-02-valores-provisorios-missoes.md</c>:
    /// a Capitã dá e recebe, derrotar 5 coelhos-de-chifre, 120 de experiência.
    /// </summary>
    [Fact]
    public void Quests_AreTheProvisionalExample()
    {
        var quest = Assert.Single(TestGameData.Real.Quests, q => q.Id == "coelhos-dos-pastos");

        Assert.Equal("coelhos-dos-pastos", quest.Id);
        Assert.Equal("Carne para a Paliçada", quest.Name);
        Assert.Equal(QuestCategory.Main, quest.Category);
        Assert.Equal("mareth-ivenn", quest.GiverNpcId);
        Assert.Equal("mareth-ivenn", quest.ReceiverNpcId);
        Assert.Equal(1, quest.MinLevel);
        Assert.Empty(quest.RequiredQuests);
        Assert.StartsWith("A vila come o que a paliçada protege", quest.OfferText);
        Assert.StartsWith("Cinco coelhos, Desbravador.", quest.ProgressText);
        Assert.StartsWith("Carne de verdade, enfim.", quest.CompletionText);
        Assert.Equal(
            new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "coelho-de-chifre", Count: 5),
            Assert.Single(quest.Objectives));

        // Recompensa provisória da 6.3: 120 de experiência, sem itens.
        Assert.NotNull(quest.Rewards);
        Assert.Equal(120, quest.RewardsOrNone.Experience);
        Assert.Empty(quest.RewardsOrNone.Items);
        Assert.True(TestGameData.Real.TryGetQuest("coelhos-dos-pastos", out _));
        Assert.False(TestGameData.Real.TryGetQuest("Coelhos-dos-pastos", out _));
    }

    [Fact]
    public void Monsters_NoRealMonsterIsABossYet()
    {
        Assert.All(TestGameData.Real.Monsters, m => Assert.False(m.Boss, m.Id));
    }

    /// <summary>
    /// Os quatro mestres de classe da Vila de Tharn (decididos em
    /// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>), com os nomes e
    /// as falas provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>.
    /// </summary>
    [Theory]
    [InlineData("mestre-bram", "Bram, mestre de armas", "bram-inicio", "dk")]
    [InlineData("mestra-kaela", "Kaela, mestra do arco", "kaela-inicio", "arqueiro")]
    [InlineData("mestre-velmor", "Velmor, mestre de magia", "velmor-inicio", "mago")]
    [InlineData("irma-ilsa", "Irmã Ilsa, mestra curandeira", "ilsa-inicio", "healer")]
    public void Npcs_Masters_TeachTheThreeSkillsOfTheirClass(string npcId, string name, string nodeId, string classId)
    {
        Assert.True(TestGameData.Real.TryGetNpc(npcId, out var npc));
        Assert.Equal(new NpcData(npcId, name, nodeId), npc);
        Assert.True(TestGameData.Real.TryGetDialog(nodeId, out var node));
        Assert.StartsWith("Só ensino a quem", node.Text);

        var skills = SkillsOf(classId).OrderBy(s => s.RequiredLevel).ToArray();
        var expected = skills
            .Select(s => new DialogChoiceData(
                $"Aprender {s.Name} (nível {s.RequiredLevel}).",
                ActionId: DialogActionIds.TeachSkill,
                ClassId: classId,
                SkillId: s.Id))
            .Append(new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close))
            .ToArray();
        Assert.Equal(expected, node.Choices);
    }

    [Fact]
    public void Npcs_AreTheNineOfTharnVillage()
    {
        Assert.Equal(
            [
                "mareth-ivenn", "mestre-bram", "mestra-kaela", "mestre-velmor", "irma-ilsa", "quadro-de-avisos-tharn",
                "irmao-doran", "olna-ferreira", "velho-tobias",
            ],
            TestGameData.Real.Npcs.Select(n => n.Id));
        Assert.All(
            TestGameData.Real.Npcs.Where(n => n.Id != "quadro-de-avisos-tharn"),
            n => Assert.Equal(NpcKind.Person, n.Kind));
    }

    /// <summary>
    /// Irmão Doran, Olna e o Velho Tobias (decididos em
    /// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>, seção 3), com os
    /// textos provisórios de <c>docs/design/2026-12-02-valores-provisorios-npcs-da-vila.md</c>.
    /// </summary>
    [Theory]
    [InlineData("irmao-doran", "Irmão Doran", "doran-inicio")]
    [InlineData("olna-ferreira", "Olna, a ferreira", "olna-inicio")]
    [InlineData("velho-tobias", "Velho Tobias", "tobias-inicio")]
    public void Npcs_VillageFolk_AreTheProvisionalNpcs(string npcId, string name, string nodeId)
    {
        Assert.True(TestGameData.Real.TryGetNpc(npcId, out var npc));
        Assert.Equal(new NpcData(npcId, name, nodeId), npc);
        Assert.True(TestGameData.Real.TryGetDialog(nodeId, out _));
    }

    [Fact]
    public void Npcs_IrmaoDoran_HealsAndTalksAboutTheTempleAndRebirth()
    {
        Assert.True(TestGameData.Real.TryGetDialog("doran-inicio", out var start));
        Assert.StartsWith("O templo é pouco mais que um telhado e uma mesa", start.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("Cuide dos meus ferimentos.", ActionId: DialogActionIds.Heal),
                new DialogChoiceData("Que templo é este?", NextNodeId: "doran-templo"),
                new DialogChoiceData("O que acontece com quem cai lá fora?", NextNodeId: "doran-renascimento"),
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
            },
            start.Choices);
        Assert.False(start.Choices[0].HasCondition);

        AssertBackAndBye("doran-templo", "doran-inicio", "Era a capela da vila");
        AssertBackAndBye("doran-renascimento", "doran-inicio", "Quem cai nos campos acorda aqui");
    }

    [Fact]
    public void Npcs_Olna_TalksAboutTheForgeTheIronAndTheSets()
    {
        Assert.True(TestGameData.Real.TryGetDialog("olna-inicio", out var start));
        Assert.StartsWith("Cuidado com a bigorna. Sou Olna.", start.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("Por que falta ferro?", NextNodeId: "olna-ferro"),
                new DialogChoiceData("O que você forja?", NextNodeId: "olna-sets"),
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
            },
            start.Choices);

        AssertBackAndBye("olna-ferro", "olna-inicio", "Ferro novo vem do sul");
        AssertBackAndBye("olna-sets", "olna-inicio", "Armadura não é para quem só passa.");
    }

    [Fact]
    public void Npcs_VelhoTobias_TellsTheNightOfAshes()
    {
        Assert.True(TestGameData.Real.TryGetDialog("tobias-inicio", out var start));
        Assert.StartsWith("Senta, se quiser. Sou Tobias.", start.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("Conte sobre a Noite das Cinzas.", NextNodeId: "tobias-noite"),
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
            },
            start.Choices);

        Assert.True(TestGameData.Real.TryGetDialog("tobias-noite", out var night));
        Assert.StartsWith("Em Tharn se conta assim:", night.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("E o rei?", NextNodeId: "tobias-rei"),
                new DialogChoiceData("E a vila, depois?", NextNodeId: "tobias-vila"),
                new DialogChoiceData("Voltar.", NextNodeId: "tobias-inicio"),
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
            },
            night.Choices);

        AssertBackAndBye("tobias-rei", "tobias-noite", "Ninguém sabe.");
        AssertBackAndBye("tobias-vila", "tobias-noite", "As granjas queimaram");
    }

    /// <summary>
    /// Os nós de Doran, Olna e Tobias: todos têm saída <c>fechar</c>, nenhum dá
    /// nem recebe missão e nenhuma escolha tem condição.
    /// </summary>
    [Fact]
    public void Npcs_VillageFolk_HaveNoQuestsAndAlwaysAWayOut()
    {
        var nodes = TestGameData.Real.Dialogs
            .Where(d => d.Id.StartsWith("doran-", StringComparison.Ordinal)
                || d.Id.StartsWith("olna-", StringComparison.Ordinal)
                || d.Id.StartsWith("tobias-", StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(10, nodes.Length);
        Assert.All(nodes, n => Assert.Contains(n.Choices, c => c.ActionId == DialogActionIds.Close));
        Assert.All(
            nodes.SelectMany(n => n.Choices),
            c =>
            {
                Assert.NotEqual(DialogActionIds.AcceptQuest, c.ActionId);
                Assert.NotEqual(DialogActionIds.DeliverQuest, c.ActionId);
                Assert.False(c.HasCondition);
            });
    }

    private static void AssertBackAndBye(string nodeId, string backTo, string textStart)
    {
        Assert.True(TestGameData.Real.TryGetDialog(nodeId, out var node), nodeId);
        Assert.StartsWith(textStart, node.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("Voltar.", NextNodeId: backTo),
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
            },
            node.Choices);
    }

    /// <summary>
    /// O quadro de avisos da Vila de Tharn (previsto em
    /// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>, seção 3), com os
    /// valores provisórios de <c>docs/design/2026-12-02-valores-provisorios-quadro-de-avisos.md</c>.
    /// </summary>
    [Fact]
    public void Npcs_NoticeBoard_IsABoardWithTheNoticesDialog()
    {
        Assert.True(TestGameData.Real.TryGetNpc("quadro-de-avisos-tharn", out var npc));
        Assert.Equal(
            new NpcData("quadro-de-avisos-tharn", "Quadro de avisos", "quadro-tharn-avisos", NpcKind.NoticeBoard),
            npc);

        Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var node));
        Assert.Equal(
            "Folhas pregadas na madeira, umas sobre as outras, algumas já desbotadas pela chuva. A guarda da paliçada paga a quem faz o serviço.",
            node.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData(
                    "Aviso: javalis nas cercas.", ActionId: DialogActionIds.AcceptQuest, QuestId: "javalis-nas-cercas"),
                new DialogChoiceData(
                    "Entregar: javalis nas cercas.", ActionId: DialogActionIds.DeliverQuest, QuestId: "javalis-nas-cercas"),
                new DialogChoiceData("Afastar-se.", ActionId: DialogActionIds.Close),
            },
            node.Choices);
    }

    [Fact]
    public void Quests_FromTheNoticeBoard_AreAllRepeatable()
    {
        var boards = TestGameData.Real.Npcs.Where(n => n.Kind == NpcKind.NoticeBoard).Select(n => n.Id).ToHashSet();
        var fromBoards = TestGameData.Real.Quests.Where(q => boards.Contains(q.GiverNpcId)).ToArray();

        Assert.NotEmpty(fromBoards);
        Assert.All(fromBoards, q => Assert.Equal(QuestCategory.Repeatable, q.Category));
    }

    /// <summary>A repetível de exemplo do quadro (valores provisórios).</summary>
    [Fact]
    public void Quests_BoarsAtTheFences_IsTheProvisionalRepeatable()
    {
        Assert.True(TestGameData.Real.TryGetQuest("javalis-nas-cercas", out var quest));

        Assert.Equal("Javalis nas Cercas", quest.Name);
        Assert.Equal(QuestCategory.Repeatable, quest.Category);
        Assert.True(quest.IsRepeatable);
        Assert.Equal("quadro-de-avisos-tharn", quest.GiverNpcId);
        Assert.Equal("quadro-de-avisos-tharn", quest.ReceiverNpcId);
        Assert.Equal(2, quest.MinLevel);
        Assert.Empty(quest.RequiredQuests);
        Assert.Equal(
            "Aviso da guarda: javalis do campo reviram as cercas dos Pastos do Moinho e espantam quem trabalha a terra. Abata seis e volte a este quadro. Paga-se sempre que o serviço for feito.",
            quest.OfferText);
        Assert.Equal("O aviso continua pregado: seis javalis nos Pastos do Moinho.", quest.ProgressText);
        Assert.Equal(
            "A guarda risca seu nome ao pé do aviso e deixa o pagamento. O aviso continua pregado: os javalis sempre voltam.",
            quest.CompletionText);
        Assert.Equal(
            new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "javali-do-campo", Count: 6),
            Assert.Single(quest.Objectives));
        Assert.Equal(90, quest.RewardsOrNone.Experience);
        Assert.Empty(quest.RewardsOrNone.Items);
    }

    [Fact]
    public void Skills_Mago_HasGroundAreaDamage()
    {
        var areas = SkillsOf("mago")
            .Where(s => s.TargetType == SkillTargetType.GroundArea
                && s.Effects.Any(e => e.Type == SkillEffectType.Damage && e.AttackType == AttackType.Magic))
            .ToArray();

        Assert.Equal(2, areas.Length);
        Assert.All(areas, s => Assert.True(s.AreaRadiusTiles > 0, s.Id));
    }

    [Fact]
    public void Skills_Healer_HasHealBuffAndDamage()
    {
        var skills = SkillsOf("healer");

        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Ally
            && s.Effects.Any(e => e.Type == SkillEffectType.Heal));
        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Ally
            && s.Effects.Any(e => e.Type == SkillEffectType.Buff));
        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Enemy
            && s.Effects.Any(e => e.Type == SkillEffectType.Damage));
    }

    [Fact]
    public void Skills_Dk_HasMeleeDamageAndDefense()
    {
        var skills = SkillsOf("dk");

        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Enemy && s.RangeTiles == 1
            && s.Effects.Any(e => e.Type == SkillEffectType.Damage && e.AttackType == AttackType.Physical));
        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Self
            && s.Effects.Any(e => e.Type == SkillEffectType.Buff && e.Stat == ModifiedStat.PhysicalDefense));
        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Enemy
            && s.Effects.Any(IsSlow));
    }

    [Fact]
    public void Skills_Arqueiro_HasRangedDamageAndControl()
    {
        var skills = SkillsOf("arqueiro");

        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Enemy && s.RangeTiles > 1
            && s.Effects.Any(e => e.Type == SkillEffectType.Damage && e.AttackType == AttackType.Physical));
        Assert.All(
            skills.Where(s => s.Effects.Any(e => e.Type == SkillEffectType.Damage)),
            s => Assert.True(s.RangeTiles > 1, s.Id));
        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Enemy
            && s.Effects.Any(e => IsSlow(e) || IsWeaken(e)));
    }

    [Fact]
    public void Skills_NamesAndDescriptionsAreFilledAndUnique()
    {
        var skills = TestGameData.Real.Skills;

        Assert.All(skills, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Name), s.Id);
            Assert.False(string.IsNullOrWhiteSpace(s.Description), s.Id);
        });
        Assert.Equal(skills.Count, skills.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    private static SkillData[] SkillsOf(string classId) =>
        TestGameData.Real.Skills.Where(s => s.ClassId == classId).ToArray();

    private static bool IsSlow(SkillEffectData effect) =>
        effect.Type == SkillEffectType.Debuff && effect.Stat == ModifiedStat.StepDurationMs && effect.Value > 0;

    private static bool IsWeaken(SkillEffectData effect) =>
        effect.Type == SkillEffectType.Debuff && effect.Value < 0
        && effect.Stat is ModifiedStat.PhysicalAttack or ModifiedStat.MagicAttack
            or ModifiedStat.PhysicalDefense or ModifiedStat.MagicDefense;

    /// <summary>
    /// As quatro classes com os atributos provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-atributos.md</c>.
    /// </summary>
    public static ClassData[] ExpectedClasses { get; } =
    [
        new ClassData(
            "dk", "DK", "Tanque e dano corpo a corpo", "Espada e escudo",
            new CharacterStats(120, 30, 12, 2, 10, 6, 1500, 1, 20, 5),
            new CharacterStats(14, 3, 3, 1, 3, 2, 0, 0, 3, 1),
            AttackType.Physical,
            ["espada-de-desbravador", "escudo-de-tabuas", .. StartingSet]),
        new ClassData(
            "arqueiro", "Arqueiro", "Dano físico à distância", "Arco (duas mãos)",
            new CharacterStats(90, 40, 14, 2, 6, 5, 1200, 6, 15, 6),
            new CharacterStats(10, 4, 4, 1, 2, 2, 0, 0, 2, 1),
            AttackType.Physical,
            ["arco-de-freixo", .. StartingSet]),
        new ClassData(
            "mago", "Mago", "Dano mágico em área", "Cajado (duas mãos)",
            new CharacterStats(70, 80, 4, 16, 4, 8, 1600, 5, 10, 15),
            new CharacterStats(8, 10, 1, 4, 1, 3, 0, 0, 2, 3),
            AttackType.Magic,
            ["cajado-de-aprendiz", .. StartingSet]),
        new ClassData(
            "healer", "Healer", "Cura e buffs", "Cetro e escudo",
            new CharacterStats(85, 70, 6, 10, 6, 10, 1400, 4, 12, 14),
            new CharacterStats(9, 9, 2, 3, 2, 4, 0, 0, 2, 3),
            AttackType.Magic,
            ["cetro-do-templo", "escudo-de-tabuas", .. StartingSet]),
    ];

    /// <summary>
    /// Set inicial comum (torso, perna e bota) de
    /// <c>docs/design/2026-12-02-valores-provisorios-equipamento.md</c>.
    /// </summary>
    private static string[] StartingSet => ["gibao-de-tharn", "calcas-de-lavrador", "botas-de-couro-cru"];

    [Fact]
    public void Classes_StartingEquipmentFitsEachClassAtLevelOne()
    {
        foreach (var cls in TestGameData.Real.Classes)
        {
            var entries = cls.StartingEquipment!
                .Select(id => Assert.IsType<ItemData>(TestGameData.Real.Items.Single(i => i.Id == id)))
                .Select(i => new Valdren.Shared.Items.EquipmentEntry(i.Equipment!.Slot, i.Id));
            Assert.True(
                Valdren.Shared.Items.Equipment.TryFromEntries(entries, TestGameData.Real, out _, out var problem),
                $"{cls.Id}: {problem}");
        }
    }

    [Theory]
    [InlineData("dk", AttackType.Physical)]
    [InlineData("arqueiro", AttackType.Physical)]
    [InlineData("mago", AttackType.Magic)]
    [InlineData("healer", AttackType.Magic)]
    public void Classes_HaveTheProvisionalBasicAttackType(string classId, AttackType expected)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        Assert.Equal(expected, cls.BasicAttack);
    }

    [Fact]
    public void Classes_AreTheFourOfTheBaseInDesignOrderWithTheirStats()
    {
        Assert.Equal(ExpectedClasses, TestGameData.Real.Classes);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    public void Classes_StatsFollowTheRoles(int level)
    {
        var stats = TestGameData.Real.Classes.ToDictionary(c => c.Id, c => StatCalculator.Compute(c, level));
        string Top(Func<CharacterStats, int> pick) =>
            Assert.Single(stats, s => pick(s.Value) == stats.Values.Max(pick)).Key;

        Assert.Equal("dk", Top(s => s.MaxHp));
        Assert.Equal("dk", Top(s => s.PhysicalDefense));
        Assert.Equal("arqueiro", Top(s => s.PhysicalAttack));
        Assert.Equal("arqueiro", Top(s => s.AttackRangeTiles));
        Assert.Equal("mago", Top(s => s.MagicAttack));
        Assert.Equal("mago", Top(s => s.MaxMp));
        Assert.Equal("healer", Top(s => s.MagicDefense));
        Assert.Equal("healer", stats.OrderByDescending(s => s.Value.MaxMp).ElementAt(1).Key);
    }

    /// <summary>
    /// Os três monstros dos Pastos do Moinho com os números provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-monstros.md</c>.
    /// </summary>
    [Fact]
    public void Monsters_AreThoseOfPastosDoMoinho()
    {
        Assert.Equal(
            new[]
            {
                new MonsterData(
                    "coelho-de-chifre", "Coelho-de-chifre", 1, 2, MonsterBehavior.Passive,
                    new CharacterStats(30, 1, 2, 0, 2, 1, 2000, 1, 0, 0),
                    new CharacterStats(6, 0, 1, 0, 1, 1, 0, 0, 0, 0),
                    AttackType.Physical, 300, 0, 10, 20000, 6, 2),
                new MonsterData(
                    "javali-do-campo", "Javali do campo", 2, 4, MonsterBehavior.Defensive,
                    new CharacterStats(50, 1, 10, 0, 3, 2, 1800, 1, 0, 0),
                    new CharacterStats(10, 0, 3, 0, 1, 1, 0, 0, 0, 0),
                    AttackType.Physical, 350, 0, 10, 30000, 15, 4),
                new MonsterData(
                    "saqueador", "Saqueador", 2, 7, MonsterBehavior.Aggressive,
                    new CharacterStats(45, 1, 11, 0, 4, 3, 1600, 1, 0, 0),
                    new CharacterStats(8, 0, 3, 0, 1, 1, 0, 0, 0, 0),
                    AttackType.Physical, 300, 5, 12, 45000, 20, 5),
            },
            TestGameData.Real.Monsters);
    }

    [Theory]
    [InlineData("coelho-de-chifre", 1, 30, 2, 2, 1, 6)]
    [InlineData("javali-do-campo", 2, 60, 13, 4, 3, 19)]
    [InlineData("saqueador", 2, 53, 14, 5, 4, 25)]
    [InlineData("saqueador", 7, 93, 29, 10, 9, 50)]
    public void Monsters_StatsAndExperienceAtLevel(
        string id, int level, int maxHp, int physicalAttack, int physicalDefense, int magicDefense, long experience)
    {
        Assert.True(TestGameData.Real.TryGetMonster(id, out var monster));

        var stats = monster.StatsAt(level);

        Assert.Equal(
            (maxHp, 1, physicalAttack, physicalDefense, magicDefense, 0, 0),
            (stats.MaxHp, stats.MaxMp, stats.PhysicalAttack, stats.PhysicalDefense, stats.MagicDefense, stats.HpRegenTenths, stats.MpRegenTenths));
        Assert.Equal(experience, monster.ExperienceAt(level));
    }

    /// <summary>
    /// A curva provisória de <c>docs/design/2026-12-02-valores-provisorios-progressao.md</c>:
    /// <c>50 × N² + 100 × N</c> do 1 ao 29, 0 no 30 e 10 % de perda em todos.
    /// </summary>
    [Fact]
    public void Levels_AreTheProvisionalCurve()
    {
        var levels = TestGameData.Real.Levels;

        Assert.Equal(30, levels.Count);
        for (var n = 1; n <= 30; n++)
        {
            var expected = n == 30 ? 0 : (50 * n * n) + (100 * n);
            Assert.Equal(new LevelData($"nivel-{n}", n, expected, 10), levels[n - 1]);
        }
    }

    [Theory]
    [InlineData(1, 150)]
    [InlineData(5, 1750)]
    [InlineData(10, 6000)]
    [InlineData(20, 22000)]
    [InlineData(29, 44950)]
    [InlineData(30, 0)]
    public void Levels_ExperienceToNextMatchesTheTable(int level, int expected)
    {
        Assert.Equal(expected, TestGameData.Real.ExperienceToNext(level));
    }

    [Fact]
    public void Levels_GrowFrom1To29AndStopAt30()
    {
        var toNext = TestGameData.Real.Levels.Select(l => l.ExperienceToNext).ToArray();

        for (var i = 1; i < 29; i++)
        {
            Assert.True(toNext[i] > toNext[i - 1], $"O nível {i + 1} não cresce em relação ao {i}.");
        }

        Assert.Equal(0, toNext[29]);

        // Do nível 1 ao 10 (soma dos níveis 1 a 9).
        Assert.Equal(18750, toNext.Take(9).Sum());
    }

    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void IsClass_AcceptsEveryClassId(string classId)
    {
        Assert.True(TestGameData.Real.IsClass(classId));
        Assert.True(TestGameData.Real.TryGetClass(classId, out var found));
        Assert.Equal(found.Name, TestGameData.Real.ClassDisplayName(classId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("DK")]
    [InlineData("Mago")]
    [InlineData("guerreiro")]
    public void IsClass_RefusesUnknownOrOtherCase(string? classId)
    {
        Assert.False(TestGameData.Real.IsClass(classId));
        Assert.False(TestGameData.Real.TryGetClass(classId, out _));
    }

    [Fact]
    public void ClassDisplayName_UnknownClass_IsTheIdItself()
    {
        Assert.Equal("guerreiro", TestGameData.Real.ClassDisplayName("guerreiro"));
    }

    [Fact]
    public void TryGetMonster_FindsByExactId()
    {
        Assert.True(TestGameData.Real.TryGetMonster("saqueador", out var found));
        Assert.Equal("Saqueador", found.Name);
        Assert.False(TestGameData.Real.TryGetMonster("Saqueador", out _));
        Assert.False(TestGameData.Real.TryGetMonster(null, out _));
    }

    [Theory]
    [InlineData("Coelho-de-chifre", "coelho-de-chifre")]
    [InlineData("Javali do campo", "javali-do-campo")]
    [InlineData("Saqueador", "saqueador")]
    public void TryGetMonsterByName_FindsByExactName(string name, string expectedId)
    {
        Assert.True(TestGameData.Real.TryGetMonsterByName(name, out var found));
        Assert.Equal(expectedId, found.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("saqueador")]
    [InlineData("SAQUEADOR")]
    [InlineData("javali do campo")]
    [InlineData("Lobo")]
    public void TryGetMonsterByName_RefusesUnknownNullOrOtherCase(string? name)
    {
        Assert.False(TestGameData.Real.TryGetMonsterByName(name, out var found));
        Assert.Null(found);
    }

    /// <summary>
    /// Os itens de exemplo de <c>docs/design/2026-12-02-valores-provisorios-itens.md</c>.
    /// </summary>
    [Fact]
    public void Items_AreTheProvisionalExamples()
    {
        ItemData Equip(
            string id, string name, EquipmentSlot slot, string[] classes, int level, bool twoHanded, ItemBonuses bonuses, ItemVisual visual) =>
            new(id, name, ItemType.Equipment, false, 1, new EquipmentData(slot, classes, level, twoHanded, bonuses, visual));

        // Peças e cores do boneco: docs/design/2026-12-02-valores-provisorios-boneco.md.
        string[] all = ["dk", "arqueiro", "mago", "healer"];
        Assert.Equal(
            new[]
            {
                Equip("espada-de-desbravador", "Espada de Desbravador", EquipmentSlot.MainHand, ["dk"], 1, false, new ItemBonuses(PhysicalAttack: 3), new ItemVisual("weapon/sword/arming")),
                Equip("escudo-de-tabuas", "Escudo de Tábuas", EquipmentSlot.OffHand, ["dk", "healer"], 1, false, new ItemBonuses(PhysicalDefense: 2), new ItemVisual("shield/crusader", "#a07848")),
                Equip("arco-de-freixo", "Arco de Freixo", EquipmentSlot.MainHand, ["arqueiro"], 1, true, new ItemBonuses(PhysicalAttack: 3), new ItemVisual("weapon/ranged/bow/normal")),
                Equip("cajado-de-aprendiz", "Cajado de Aprendiz", EquipmentSlot.MainHand, ["mago"], 1, true, new ItemBonuses(MagicAttack: 3), new ItemVisual("weapon/magic/simple")),
                Equip("cetro-do-templo", "Cetro do Templo", EquipmentSlot.MainHand, ["healer"], 1, false, new ItemBonuses(MaxMp: 5, MagicAttack: 2), new ItemVisual("weapon/magic/simple", "#e0c070")),
                Equip("gibao-de-tharn", "Gibão de Tharn", EquipmentSlot.Chest, all, 1, false, new ItemBonuses(MaxHp: 10, PhysicalDefense: 2), new ItemVisual("torso/armour/leather/male")),
                Equip("calcas-de-lavrador", "Calças de Lavrador", EquipmentSlot.Legs, all, 1, false, new ItemBonuses(PhysicalDefense: 1), new ItemVisual("legs/pantaloons/male", "#8a7a5a")),
                Equip("botas-de-couro-cru", "Botas de Couro Cru", EquipmentSlot.Boots, all, 1, false, new ItemBonuses(PhysicalDefense: 1), new ItemVisual("feet/boots/basic/male")),
                Equip("capa-de-viagem", "Capa de Viagem", EquipmentSlot.Cloak, all, 5, false, new ItemBonuses(MagicDefense: 1), new ItemVisual("cape/solid", "#5a6a48")),
                new ItemData("carta-do-comprador", "Carta do Comprador", ItemType.Quest, false, 1),
                new ItemData("pedra-com-marca", "Pedra com Marca do Reino", ItemType.Quest, true, 20),
            },
            TestGameData.Real.Items);
    }

    [Fact]
    public void Items_EquipmentUsesOnlyRealClasses()
    {
        Assert.All(
            TestGameData.Real.Items.Where(i => i.Equipment is not null),
            i => Assert.All(i.Equipment!.AllowedClasses, c => Assert.True(TestGameData.Real.IsClass(c), $"{i.Id}: {c}")));
    }

    [Fact]
    public void TryGetItem_FindsByExactId()
    {
        Assert.True(TestGameData.Real.TryGetItem("pedra-com-marca", out var found));
        Assert.Equal(20, found.MaxStack);
        Assert.False(TestGameData.Real.TryGetItem("Pedra-com-marca", out _));
        Assert.False(TestGameData.Real.TryGetItem(null, out _));
    }

    [Fact]
    public void GameData_RepeatedId_IsRefused()
    {
        var dk = new ClassData("dk", "DK", "Papel", "Arma", CharacterStats.Zero, CharacterStats.Zero);

        Assert.Throws<ArgumentException>(() => new GameData([dk, dk], []));
    }
}
