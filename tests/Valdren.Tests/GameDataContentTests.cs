using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Conteúdo dos arquivos reais de <c>data/</c>: as classes da tabela
/// **decidida** de <c>docs/design/2026-11-30-base-do-jogo.md</c> e os monstros
/// e chefes dos Campos de Tharn de <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>.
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
            "quests.json", "appearance.json",
            "sons.json",
        })
        {
            var text = File.ReadAllText(Path.Combine(TestGameData.DataDir, file));
            using var document = System.Text.Json.JsonDocument.Parse(text);
            Assert.True(document.RootElement.GetProperty("provisorio").GetBoolean(), file);
        }
    }

    /// <summary>
    /// O ouro (#237, decidido por delegação, a revisar): o item <c>ouro</c>, do
    /// tipo <c>moeda</c>, empilhável até 1.000.000.000.
    /// </summary>
    [Fact]
    public void Gold_IsACurrencyItemThatStacksToOneBillion()
    {
        Assert.True(TestGameData.Real.TryGetItem("ouro", out var gold));

        Assert.Equal(new ItemData("ouro", "Ouro", ItemType.Currency, true, 1_000_000_000), gold);
    }

    /// <summary>
    /// A aparência **decidida** em 2026-12-02 (#135): 2 gêneros, 4 tons de
    /// pele, 6 penteados e 6 cores de cabelo, com os valores LPC da tabela de
    /// <c>docs/arte/licencas.md</c>, e os ids provisórios de
    /// <c>docs/design/2026-12-03-valores-provisorios-aparencia.md</c>.
    /// </summary>
    [Fact]
    public void Appearance_IsTheDecidedOptionsWithTheLpcValues()
    {
        string[] LpcOf(AppearanceOption option) =>
            TestGameData.Real.Appearance.Where(a => a.Option == option).Select(a => a.Lpc).ToArray();

        Assert.Equal(["male", "female"], LpcOf(AppearanceOption.Gender));
        Assert.Equal(["light", "olive", "taupe", "brown"], LpcOf(AppearanceOption.SkinTone));
        Assert.Equal(["plain", "long_straight", "buzzcut", "bob", "curly_short", "page"], LpcOf(AppearanceOption.Hairstyle));
        Assert.Equal(["black", "dark_brown", "chestnut", "blonde", "redhead", "gray"], LpcOf(AppearanceOption.HairColor));
        Assert.Equal(18, TestGameData.Real.Appearance.Count);
        Assert.All(TestGameData.Real.Appearance, a => Assert.False(string.IsNullOrWhiteSpace(a.Name)));
        Assert.Equal(
            [
                "masculino", "feminino",
                "pele-clara", "pele-oliva", "pele-morena", "pele-escura",
                "penteado-liso", "penteado-longo", "penteado-raspado", "penteado-chanel", "penteado-cacheado", "penteado-pajem",
                "cabelo-preto", "cabelo-castanho-escuro", "cabelo-castanho", "cabelo-loiro", "cabelo-ruivo", "cabelo-grisalho",
            ],
            TestGameData.Real.Appearance.Select(a => a.Id));
    }

    [Fact]
    public void AppearanceDefaults_ExistInTheirOptions()
    {
        var data = TestGameData.Real;

        Assert.True(data.IsAppearance(Valdren.Shared.Appearance.CharacterLookDefaults.GenderId, AppearanceOption.Gender));
        Assert.True(data.IsAppearance(Valdren.Shared.Appearance.CharacterLookDefaults.SkinToneId, AppearanceOption.SkinTone));
        Assert.True(data.IsAppearance(Valdren.Shared.Appearance.CharacterLookDefaults.HairstyleId, AppearanceOption.Hairstyle));
        Assert.True(data.IsAppearance(Valdren.Shared.Appearance.CharacterLookDefaults.HairColorId, AppearanceOption.HairColor));
        Assert.True(Valdren.Shared.Appearance.CharacterLooks.IsValid(Valdren.Shared.Appearance.CharacterLookDefaults.Look, data));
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
            TestGameData.Real.Skills.Where(s => !s.IsMonsterSkill).Select(s => s.Id));
    }

    /// <summary>
    /// As 4 skills de monstro (sem classe), as 4 últimas do arquivo: as 2 do
    /// Acólito do culto, com os valores provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-monstros.md</c>, e as 2
    /// dos chefes (ver <see cref="Skills_TheTwoBossSkills"/>).
    /// </summary>
    [Fact]
    public void Skills_TheFourMonsterSkills_TheAcolyteOnes()
    {
        string[] expected = ["marca-da-fraqueza", "lanca-de-cinza", "furia-do-meio-nome", "chuva-de-cinzas"];
        var monsterSkills = TestGameData.Real.Skills.Where(s => s.IsMonsterSkill).ToArray();
        Assert.Equal(expected, monsterSkills.Select(s => s.Id));
        Assert.Equal(expected, TestGameData.Real.Skills.TakeLast(4).Select(s => s.Id));

        var mark = monsterSkills[0];
        Assert.Equal(
            ("Marca da fraqueza", (string?)null, 1, 0, 16000, 4, SkillTargetType.Enemy, 0),
            (mark.Name, mark.ClassId, mark.RequiredLevel, mark.ManaCost, mark.CooldownMs, mark.RangeTiles, mark.TargetType, mark.AreaRadiusTiles));
        Assert.Equal(
            new[]
            {
                new SkillEffectData(SkillEffectType.Debuff, Stat: ModifiedStat.PhysicalAttack, Mode: StatModifierMode.Percent, Value: -20, DurationMs: 8000),
                new SkillEffectData(SkillEffectType.Debuff, Stat: ModifiedStat.MagicAttack, Mode: StatModifierMode.Percent, Value: -20, DurationMs: 8000),
            },
            mark.Effects);

        var spear = monsterSkills[1];
        Assert.Equal(
            ("Lança de cinza", (string?)null, 1, 0, 8000, 4, SkillTargetType.Enemy, 0),
            (spear.Name, spear.ClassId, spear.RequiredLevel, spear.ManaCost, spear.CooldownMs, spear.RangeTiles, spear.TargetType, spear.AreaRadiusTiles));
        Assert.Equal(
            new SkillEffectData(SkillEffectType.Damage, AttackType: AttackType.Magic, Power: 6, AttackPercent: 120),
            Assert.Single(spear.Effects));
    }

    /// <summary>
    /// As 2 skills de chefe (tarefa 8.7), sem classe e com mana 0, com os
    /// valores provisórios de <c>docs/design/2026-12-02-valores-provisorios-chefes.md</c>:
    /// a Fúria do Meio-Nome (Brask, buff próprio) e a Chuva de Cinzas (Arauto, área no chão).
    /// </summary>
    [Fact]
    public void Skills_TheTwoBossSkills()
    {
        Assert.True(TestGameData.Real.TryGetSkill("furia-do-meio-nome", out var fury));
        Assert.Equal(
            ("Fúria do Meio-Nome", (string?)null, 1, 0, 0, 0, SkillTargetType.Self, 0),
            (fury.Name, fury.ClassId, fury.RequiredLevel, fury.ManaCost, fury.CooldownMs, fury.RangeTiles, fury.TargetType, fury.AreaRadiusTiles));
        Assert.Equal(
            new SkillEffectData(SkillEffectType.Buff, Stat: ModifiedStat.AttackIntervalMs, Mode: StatModifierMode.Percent, Value: -35, DurationMs: 8000),
            Assert.Single(fury.Effects));

        Assert.True(TestGameData.Real.TryGetSkill("chuva-de-cinzas", out var rain));
        Assert.Equal(
            ("Chuva de Cinzas", (string?)null, 1, 0, 8000, 6, SkillTargetType.GroundArea, 1),
            (rain.Name, rain.ClassId, rain.RequiredLevel, rain.ManaCost, rain.CooldownMs, rain.RangeTiles, rain.TargetType, rain.AreaRadiusTiles));
        Assert.Equal(
            new SkillEffectData(SkillEffectType.Damage, AttackType: AttackType.Magic, Power: 6, AttackPercent: 80),
            Assert.Single(rain.Effects));
    }

    [Fact]
    public void Skills_MonsterSkillsAreNeverUnlockedForAPlayer()
    {
        foreach (var skill in TestGameData.Real.Skills.Where(s => s.IsMonsterSkill))
        {
            foreach (var cls in TestGameData.Real.Classes)
            {
                Assert.False(GameData.IsUnlocked(skill, cls.Id, 30), $"{skill.Id} {cls.Id}");
            }

            Assert.False(GameData.IsUnlocked(skill, null, 30), skill.Id);
            Assert.DoesNotContain(skill, TestGameData.Real.UnlockedSkills(null, 30));
            Assert.Equal(
                Valdren.Shared.Messages.SkillLearnRejectReason.WrongClass,
                Valdren.Shared.Skills.SkillLearning.Check(skill, null, 30, null, 0, 3));
            Assert.Equal(
                Valdren.Shared.Messages.SkillLearnRejectReason.WrongClass,
                Valdren.Shared.Skills.SkillLearning.Check(skill, "mago", 30, null, 0, 3));
        }
    }

    /// <summary>
    /// Níveis das skills de cada classe. Desde a #230, o Lampejo do Cetro (a
    /// skill inicial do Healer) desce do nível 5 para o 1: o Healer fica com
    /// duas no nível 1 e nenhuma no 5.
    /// </summary>
    [Theory]
    [InlineData("dk", new[] { 1, 5, 10 })]
    [InlineData("arqueiro", new[] { 1, 5, 10 })]
    [InlineData("mago", new[] { 1, 5, 10 })]
    [InlineData("healer", new[] { 1, 1, 10 })]
    public void Skills_EachClassHasTheExpectedSkillLevels(string classId, int[] expected)
    {
        var levels = TestGameData.Real.Skills
            .Where(s => s.ClassId == classId)
            .Select(s => s.RequiredLevel)
            .Order()
            .ToArray();

        Assert.Equal(expected, levels);
    }

    [Theory]
    [InlineData("dk", new[] { "talho-firme" })]
    [InlineData("arqueiro", new[] { "flecha-certeira" })]
    [InlineData("mago", new[] { "seta-de-brasa" })]
    [InlineData("healer", new[] { "toque-de-alivio", "lampejo-do-cetro" })]
    public void UnlockedSkills_AtLevel10_AreTheThreeOfTheClass(string classId, string[] atLevel4Expected)
    {
        var ofClass = TestGameData.Real.Skills.Where(s => s.ClassId == classId).ToArray();

        Assert.Equal(ofClass, TestGameData.Real.UnlockedSkills(classId, 10));
        var atLevel4 = TestGameData.Real.UnlockedSkills(classId, 4);
        Assert.Equal(atLevel4Expected, atLevel4.Select(s => s.Id));
        Assert.All(atLevel4, s => Assert.Equal((1, classId), (s.RequiredLevel, s.ClassId)));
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
        Assert.Equal(new NpcData("mareth-ivenn", "Capitã Mareth Ivenn", "mareth-boas-vindas"), npc with { Appearance = null });

        Assert.True(TestGameData.Real.TryGetDialog(npc.DialogId, out var welcome));
        Assert.StartsWith("Mais uma leva de Desbravadores.", welcome.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData(
                    "Cheguei com a leva do sul.", ActionId: DialogActionIds.AcceptQuest, QuestId: "chegada-a-tharn"),
                new DialogChoiceData(
                    "Falei com o templo e com a forja.", ActionId: DialogActionIds.DeliverQuest, QuestId: "chegada-a-tharn"),
                new DialogChoiceData(
                    "Há trabalho nos pastos?", ActionId: DialogActionIds.AcceptQuest, QuestId: "coelhos-dos-pastos"),
                new DialogChoiceData(
                    "Os coelhos foram abatidos.", ActionId: DialogActionIds.DeliverQuest, QuestId: "coelhos-dos-pastos"),
                new DialogChoiceData(
                    "O que houve com as carroças?", ActionId: DialogActionIds.AcceptQuest, QuestId: "a-carroca-roubada"),
                new DialogChoiceData(
                    "Achei a carroça.", ActionId: DialogActionIds.DeliverQuest, QuestId: "a-carroca-roubada"),
                new DialogChoiceData(
                    "O que a carroça levava?", ActionId: DialogActionIds.AcceptQuest, QuestId: "ferro-e-pedra"),
                Accept("Para onde os saqueadores levam as pedras?", "olhos-sobre-o-vau"),
                Deliver("Vi o acampamento do Vau.", "olhos-sobre-o-vau"),
                Accept("Como tomamos o acampamento?", "o-acampamento-do-vau"),
                Deliver("O acampamento está mais fraco.", "o-acampamento-do-vau"),
                Accept("É hora de enfrentar Brask?", "o-meio-nome"),
                Deliver("Brask caiu. Ele levava isto.", "o-meio-nome"),
                Accept("O que fazemos com a carta?", "as-marcas-da-carta"),
                Accept("O Tobias reconheceu as marcas.", "o-sinal-nas-colinas"),
                Deliver("Estive na torre de vigia.", "o-sinal-nas-colinas"),
                Accept("Do que a vila precisa agora?", "espigas-das-granjas"),
                Deliver("Trouxe as espigas das Granjas.", "espigas-das-granjas"),
                Accept("O que se ouve das Granjas Queimadas?", "os-mortos-das-granjas"),
                Deliver("Os mortos das Granjas não descansam.", "os-mortos-das-granjas"),
                Accept("Para onde vai o rastro?", "o-rastro-ate-a-mata"),
                Deliver("Achei o santuário na Orla da Mata.", "o-rastro-ate-a-mata"),
                Accept("Quem guarda o santuário?", "o-arauto-cinzento"),
                Deliver("O Arauto Cinzento caiu. Ele guardava isto.", "o-arauto-cinzento"),
                new DialogChoiceData("O que aconteceu com este lugar?", NextNodeId: "mareth-sobre-tharn"),
                new DialogChoiceData("Estou pronto para servir.", NextNodeId: "mareth-pronto"),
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
                    new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
                    new DialogChoiceData("Voltar.", NextNodeId: "mareth-boas-vindas"),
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
    /// a Capitã dá e recebe, derrotar 5 coelhos-de-chifre, 150 de experiência (#222).
    /// Desde a 8.4a é a 2ª missão principal do ato 1 e exige a <c>chegada-a-tharn</c>.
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
        Assert.Equal(["chegada-a-tharn"], quest.RequiredQuests);
        Assert.StartsWith("A vila come o que a paliçada protege", quest.OfferText);
        Assert.StartsWith("Cinco coelhos, Desbravador.", quest.ProgressText);
        Assert.StartsWith("Carne de verdade, enfim.", quest.CompletionText);
        Assert.Equal(
            new QuestObjectiveData(QuestObjectiveType.Defeat, MonsterId: "coelho-de-chifre", Count: 5),
            Assert.Single(quest.Objectives));

        // Recompensa provisória da 6.3 (120), revista na cadeia única da #222:
        // 150 de experiência; desde a #233, também 5 tônicos de cicatriz.
        Assert.NotNull(quest.Rewards);
        Assert.Equal(150, quest.RewardsOrNone.Experience);
        Assert.Equal([new QuestRewardItemData("tonico-de-cicatriz", 5)], quest.RewardsOrNone.Items);
        Assert.True(TestGameData.Real.TryGetQuest("coelhos-dos-pastos", out _));
        Assert.False(TestGameData.Real.TryGetQuest("Coelhos-dos-pastos", out _));
    }

    /// <summary>
    /// Só Brask e o Arauto Cinzento são chefes, com nível fixo, o
    /// reaparecimento próprio (provisórios), uma skill de chefe cada e as
    /// fases (tarefa 8.7).
    /// </summary>
    [Fact]
    public void Monsters_OnlyBraskAndTheHeraldAreBosses()
    {
        Assert.Equal(
            ["brask-o-meio-nome", "arauto-cinzento"],
            TestGameData.Real.Monsters.Where(m => m.Boss).Select(m => m.Id));

        Assert.True(TestGameData.Real.TryGetMonster("brask-o-meio-nome", out var brask));
        Assert.Equal((5, 5, 120000), (brask.MinLevel, brask.MaxLevel, brask.RespawnMs));
        Assert.True(TestGameData.Real.TryGetMonster("arauto-cinzento", out var herald));
        Assert.Equal((10, 10, 300000), (herald.MinLevel, herald.MaxLevel, herald.RespawnMs));
        Assert.Equal(["furia-do-meio-nome"], brask.SkillIds);
        Assert.Equal(["chuva-de-cinzas"], herald.SkillIds);
        Assert.Single(brask.PhaseList);
        Assert.Equal(2, herald.PhaseList.Count);
    }

    /// <summary>
    /// Os quatro mestres de classe da Vila de Tharn (decididos em
    /// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>), com os nomes e
    /// as falas provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md</c>.
    /// Desde a #230, o mestre não oferece a skill inicial da classe (o
    /// personagem já nasce com ela), só as seguintes.
    /// </summary>
    [Theory]
    [InlineData("mestre-bram", "Bram, mestre de armas", "bram-inicio", "dk")]
    [InlineData("mestra-kaela", "Kaela, mestra do arco", "kaela-inicio", "arqueiro")]
    [InlineData("mestre-velmor", "Velmor, mestre de magia", "velmor-inicio", "mago")]
    [InlineData("irma-ilsa", "Irmã Ilsa, mestra curandeira", "ilsa-inicio", "healer")]
    public void Npcs_Masters_TeachTheSkillsOfTheirClass_ExceptTheStartingOne(
        string npcId, string name, string nodeId, string classId)
    {
        Assert.True(TestGameData.Real.TryGetNpc(npcId, out var npc));
        Assert.Equal(new NpcData(npcId, name, nodeId), npc with { Appearance = null });
        Assert.True(TestGameData.Real.TryGetDialog(nodeId, out var node));
        Assert.StartsWith("Só ensino a quem", node.Text);

        var starting = TestGameData.Real.StartingSkillOf(classId);
        Assert.NotNull(starting);
        var skills = SkillsOf(classId).Where(s => s.Id != starting.Id).OrderBy(s => s.RequiredLevel).ToArray();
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
        Assert.Equal(new NpcData(npcId, name, nodeId), npc with { Appearance = null });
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
                Accept("Faltam curativos?", "erva-para-o-templo"),
                Deliver("Trouxe a erva-de-cicatriz.", "erva-para-o-templo"),
                Accept("Como preparo o templo para o ataque?", "juncos-do-vau"),
                Deliver("Trouxe os juncos do vau.", "juncos-do-vau"),
                new DialogChoiceData("Cuide dos meus ferimentos.", ActionId: DialogActionIds.Heal),
                new DialogChoiceData("Que templo é este?", NextNodeId: "doran-templo"),
                new DialogChoiceData("O que acontece com quem cai lá fora?", NextNodeId: "doran-renascimento"),
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
            },
            start.Choices);
        Assert.False(start.Choices.Single(c => c.ActionId == DialogActionIds.Heal).HasCondition);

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
                Accept("Posso arranjar ferro?", "ferro-roubado"),
                Deliver("Trouxe o ferro dos saqueadores.", "ferro-roubado"),
                Accept("Pedra que anda?", "pedra-que-anda"),
                Deliver("Trouxe os núcleos dos guardiões.", "pedra-que-anda"),
                Deliver("A Capitã mandou mostrar estas pedras.", "ferro-e-pedra"),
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
                Accept("Quem servia na torre das colinas?", "a-insignia-do-vigia"),
                Deliver("Trouxe a insígnia do vigia.", "a-insignia-do-vigia"),
                Accept("E a granja do norte?", "a-casa-da-granja-norte"),
                Deliver("Trouxe a caixa da granja do norte.", "a-casa-da-granja-norte"),
                Deliver("A Capitã mandou mostrar esta carta.", "as-marcas-da-carta"),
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
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
                new DialogChoiceData("Voltar.", NextNodeId: "tobias-inicio"),
            },
            night.Choices);

        AssertBackAndBye("tobias-rei", "tobias-noite", "Ninguém sabe.");
        AssertBackAndBye("tobias-vila", "tobias-noite", "As granjas queimaram");
    }

    /// <summary>
    /// Decisão da #133: o Velho Tobias nasceu depois da Noite das Cinzas. Os
    /// textos dele e sobre ele não supõem que viveu a queda (issue #161).
    /// </summary>
    [Fact]
    public void Npcs_VelhoTobias_BornAfterTheFall()
    {
        Assert.True(TestGameData.Real.TryGetDialog("tobias-vila", out var village));
        Assert.DoesNotContain("Fui dos últimos a sair", village.Text, StringComparison.Ordinal);
        Assert.Contains("ficou", village.Text, StringComparison.Ordinal);

        Assert.True(TestGameData.Real.TryGetDialog("tobias-inicio", out var start));
        Assert.Contains("o mais velho", start.Text, StringComparison.Ordinal);

        Assert.True(TestGameData.Real.TryGetQuest("a-insignia-do-vigia", out var insignia));
        Assert.DoesNotContain("Meu irmão", insignia.OfferText, StringComparison.Ordinal);
        Assert.True(TestGameData.Real.TryGetQuest("a-casa-da-granja-norte", out var farm));
        Assert.DoesNotContain("Minha irmã", farm.OfferText, StringComparison.Ordinal);
        Assert.True(TestGameData.Real.TryGetQuest("o-meio-nome", out var halfName));
        Assert.DoesNotContain("viu este reino", halfName.CompletionText, StringComparison.Ordinal);
    }

    /// <summary>
    /// Os nós de Doran, Olna e Tobias: todos têm saída <c>fechar</c>; as únicas
    /// escolhas com condição são as de missão, só no nó inicial de cada um e
    /// todas de missões da cadeia principal dadas e recebidas por aquele NPC
    /// (#222), menos as entregas das dadas pela Capitã: a <c>ferro-e-pedra</c>
    /// à Olna (tarefa 8.4a) e a <c>as-marcas-da-carta</c> ao Tobias (tarefa 8.4b).
    /// </summary>
    [Fact]
    public void Npcs_VillageFolk_OnlyTheirChainQuestsInTheStartNodeAndAlwaysAWayOut()
    {
        var starts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["doran-inicio"] = "irmao-doran",
            ["olna-inicio"] = "olna-ferreira",
            ["tobias-inicio"] = "velho-tobias",
        };
        var nodes = TestGameData.Real.Dialogs
            .Where(d => d.Id.StartsWith("doran-", StringComparison.Ordinal)
                || d.Id.StartsWith("olna-", StringComparison.Ordinal)
                || d.Id.StartsWith("tobias-", StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(10, nodes.Length);
        Assert.All(nodes, n => Assert.Contains(n.Choices, c => c.ActionId == DialogActionIds.Close));
        foreach (var node in nodes)
        {
            foreach (var choice in node.Choices)
            {
                var isQuest = choice.ActionId is DialogActionIds.AcceptQuest or DialogActionIds.DeliverQuest;
                Assert.Equal(isQuest, choice.HasCondition);
                if (!isQuest)
                {
                    continue;
                }

                Assert.True(starts.TryGetValue(node.Id, out var npcId), $"{node.Id}: missão fora do nó inicial");
                Assert.Null(choice.MinLevel);
                Assert.Null(choice.ClassId);
                Assert.True(TestGameData.Real.TryGetQuest(choice.QuestId!, out var quest), choice.QuestId);
                if (quest.Id is "ferro-e-pedra" or "as-marcas-da-carta")
                {
                    var expectedNode = quest.Id == "ferro-e-pedra" ? "olna-inicio" : "tobias-inicio";
                    Assert.Equal((expectedNode, DialogActionIds.DeliverQuest), (node.Id, choice.ActionId));
                    Assert.Equal(QuestCategory.Main, quest.Category);
                    Assert.Equal(("mareth-ivenn", npcId), (quest.GiverNpcId, quest.ReceiverNpcId));
                    continue;
                }

                Assert.Equal(QuestCategory.Main, quest.Category);
                Assert.Equal(npcId, quest.GiverNpcId);
                Assert.Equal(npcId, quest.ReceiverNpcId);
            }
        }
    }

    private static DialogChoiceData Accept(string text, string questId) =>
        new(text, ActionId: DialogActionIds.AcceptQuest, QuestId: questId);

    private static DialogChoiceData Deliver(string text, string questId) =>
        new(text, ActionId: DialogActionIds.DeliverQuest, QuestId: questId);

    private static void AssertBackAndBye(string nodeId, string backTo, string textStart)
    {
        Assert.True(TestGameData.Real.TryGetDialog(nodeId, out var node), nodeId);
        Assert.StartsWith(textStart, node.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("Até logo.", ActionId: DialogActionIds.Close),
                new DialogChoiceData("Voltar.", NextNodeId: backTo),
            },
            node.Choices);
    }

    /// <summary>
    /// O quadro de avisos da Vila de Tharn (previsto em
    /// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>, seção 3),
    /// desativado na #222: continua no mapa, sem missões, e manda à Capitã
    /// (<c>docs/design/2026-12-03-valores-provisorios-cadeia-principal.md</c>).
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
            "Folhas pregadas na madeira, desbotadas pela chuva. Por cima de todas, um aviso novo: a guarda não paga mais por serviço avulso. Quem quer trabalho fala com a Capitã, no posto.",
            node.Text);
        Assert.Equal(
            new[]
            {
                new DialogChoiceData("Afastar-se.", ActionId: DialogActionIds.Close),
            },
            node.Choices);
    }

    /// <summary>Com a cadeia única (#222), o quadro não dá nenhuma missão.</summary>
    [Fact]
    public void Quests_NoneComesFromTheNoticeBoard()
    {
        var boards = TestGameData.Real.Npcs.Where(n => n.Kind == NpcKind.NoticeBoard).Select(n => n.Id).ToHashSet();

        Assert.NotEmpty(boards);
        Assert.DoesNotContain(TestGameData.Real.Quests, q => boards.Contains(q.GiverNpcId) || boards.Contains(q.ReceiverNpcId));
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

    /// <summary>
    /// Decisão do Lucas (2026-12-03, #229): todas as classes atacam à
    /// distância. Toda classe real tem alcance de pelo menos 2 tiles no ataque
    /// básico, e toda skill de classe com efeito de dano também.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    public void Classes_AllAttackFromADistance(int level)
    {
        Assert.All(
            TestGameData.Real.Classes,
            c => Assert.True(StatCalculator.Compute(c, level).AttackRangeTiles >= 2, c.Id));
        Assert.All(
            TestGameData.Real.Skills.Where(s => !s.IsMonsterSkill && s.Effects.Any(e => e.Type == SkillEffectType.Damage)),
            s => Assert.True(s.RangeTiles >= 2, s.Id));
    }

    [Fact]
    public void Skills_Dk_HasRangedPhysicalDamageAndDefense()
    {
        var skills = SkillsOf("dk");

        Assert.Contains(skills, s => s.TargetType == SkillTargetType.Enemy && s.RangeTiles > 1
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
            "dk", "DK", "Tanque e dano físico", "Espada e escudo",
            new CharacterStats(120, 30, 12, 2, 10, 6, 1500, 3, 20, 5),
            new CharacterStats(14, 3, 3, 1, 3, 2, 0, 0, 3, 1),
            AttackType.Physical,
            [
                "espada-de-desbravador", "escudo-de-tabuas",
                "elmo-do-recruta", "gibao-do-recruta", "calcas-do-recruta", "luvas-do-recruta", "botas-do-recruta", "capa-do-recruta",
            ],
            StartingSkill: "talho-firme"),
        new ClassData(
            "arqueiro", "Arqueiro", "Dano físico à distância", "Arco (duas mãos)",
            new CharacterStats(90, 40, 14, 2, 6, 5, 1200, 6, 15, 6),
            new CharacterStats(10, 4, 4, 1, 2, 2, 0, 0, 2, 1),
            AttackType.Physical,
            [
                "arco-de-freixo",
                "capuz-do-batedor", "gibao-do-batedor", "calcas-do-batedor", "luvas-do-batedor", "botas-do-batedor", "capa-do-batedor",
            ],
            StartingSkill: "flecha-certeira"),
        new ClassData(
            "mago", "Mago", "Dano mágico em área", "Cajado (duas mãos)",
            new CharacterStats(70, 80, 4, 16, 4, 8, 1600, 5, 10, 15),
            new CharacterStats(8, 10, 1, 4, 1, 3, 0, 0, 2, 3),
            AttackType.Magic,
            [
                "cajado-de-aprendiz",
                "capuz-do-aprendiz", "tunica-do-aprendiz", "calcas-do-aprendiz", "luvas-do-aprendiz", "botas-do-aprendiz", "capa-do-aprendiz",
            ],
            StartingSkill: "seta-de-brasa"),
        new ClassData(
            "healer", "Healer", "Cura e buffs", "Cetro e escudo",
            new CharacterStats(85, 70, 6, 10, 6, 10, 1400, 4, 12, 14),
            new CharacterStats(9, 9, 2, 3, 2, 4, 0, 0, 2, 3),
            AttackType.Magic,
            [
                "cetro-do-templo", "escudo-de-tabuas",
                "capuz-do-novico", "tunica-do-novico", "calcas-do-novico", "luvas-do-novico", "botas-do-novico", "capa-do-novico",
            ],
            StartingSkill: "lampejo-do-cetro"),
    ];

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
        // O texto curto (description) é conferido em CharacterCreationTests.
        Assert.Equal(ExpectedClasses, TestGameData.Real.Classes.Select(c => c with { Description = null }));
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
    /// Os 8 monstros e os 2 chefes dos Campos de Tharn (nomes, faixas e
    /// comportamentos decididos em <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>)
    /// com os números provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-monstros.md</c>. A lista
    /// de skills é conferida à parte (o <c>record</c> a compara por referência).
    /// </summary>
    [Fact]
    public void Monsters_AreTheTenOfCamposDeTharn()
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
                    AttackType.Physical, 300, 5, 12, 45000, 20, 5, MinGroupSize: 2, MaxGroupSize: 3),
                new MonsterData(
                    "saqueador-arqueiro", "Saqueador arqueiro", 4, 7, MonsterBehavior.Aggressive,
                    new CharacterStats(35, 1, 12, 0, 3, 3, 1800, 5, 0, 0),
                    new CharacterStats(7, 0, 3, 0, 1, 1, 0, 0, 0, 0),
                    AttackType.Physical, 300, 6, 12, 45000, 20, 5),
                new MonsterData(
                    "lobo-das-colinas", "Lobo das colinas", 5, 7, MonsterBehavior.Aggressive,
                    new CharacterStats(40, 1, 12, 0, 3, 3, 1400, 1, 0, 0),
                    new CharacterStats(8, 0, 3, 0, 1, 1, 0, 0, 0, 0),
                    AttackType.Physical, 250, 6, 12, 40000, 18, 5, MinGroupSize: 3, MaxGroupSize: 4),
                new MonsterData(
                    "morto-das-granjas", "Morto das Granjas", 6, 8, MonsterBehavior.Aggressive,
                    new CharacterStats(80, 1, 14, 0, 6, 5, 2200, 1, 0, 0),
                    new CharacterStats(12, 0, 3, 0, 2, 1, 0, 0, 0, 0),
                    AttackType.Physical, 500, 4, 10, 50000, 30, 7),
                new MonsterData(
                    "acolito-do-culto", "Acólito do culto", 7, 10, MonsterBehavior.Aggressive,
                    new CharacterStats(45, 1, 0, 14, 4, 8, 2000, 3, 0, 0),
                    new CharacterStats(7, 0, 0, 3, 1, 2, 0, 0, 0, 0),
                    AttackType.Magic, 300, 5, 12, 50000, 28, 7),
                new MonsterData(
                    "guardiao-de-pedra", "Guardião de pedra", 8, 10, MonsterBehavior.Aggressive,
                    new CharacterStats(120, 1, 20, 0, 8, 6, 2400, 1, 0, 0),
                    new CharacterStats(16, 0, 4, 0, 2, 2, 0, 0, 0, 0),
                    AttackType.Physical, 550, 4, 6, 60000, 40, 9),
                new MonsterData(
                    "brask-o-meio-nome", "Brask, o Meio-Nome", 5, 5, MonsterBehavior.Aggressive,
                    new CharacterStats(260, 1, 22, 0, 12, 6, 1600, 1, 0, 0),
                    CharacterStats.Zero,
                    AttackType.Physical, 300, 5, 6, 120000, 150, 0, Boss: true),
                new MonsterData(
                    "arauto-cinzento", "Arauto Cinzento", 10, 10, MonsterBehavior.Aggressive,
                    new CharacterStats(1200, 1, 0, 50, 22, 26, 2000, 3, 0, 0),
                    CharacterStats.Zero,
                    AttackType.Magic, 350, 6, 10, 300000, 600, 0, Boss: true),
            },
            TharnMonsters().Select(m => m with { Skills = null, Phases = null, Appearance = null }));

        // Os dez de Tharn não têm tabela de loot (#239): só os dos pontos de caça têm drops.
        Assert.All(TharnMonsters(), m => Assert.Null(m.Drops));

        Assert.Equal(
            ["acolito-do-culto", "brask-o-meio-nome", "arauto-cinzento"],
            TestGameData.Real.Monsters.Where(m => m.Skills is not null).Select(m => m.Id));
        Assert.Equal(
            ["brask-o-meio-nome", "arauto-cinzento"],
            TestGameData.Real.Monsters.Where(m => m.Phases is not null).Select(m => m.Id));
    }

    /// <summary>Ids dos quatro monstros dos pontos de caça (#239), na ordem de <c>data/monsters.json</c>.</summary>
    private static readonly string[] HuntingMonsterIds = ["cavador-morto", "capataz-morto", "cavaleiro-morto", "besteiro-morto"];

    /// <summary>Os dez monstros dos Campos de Tharn: todos menos os dos pontos de caça (#239).</summary>
    private static IEnumerable<MonsterData> TharnMonsters() =>
        TestGameData.Real.Monsters.Where(m => !HuntingMonsterIds.Contains(m.Id));

    /// <summary>
    /// Os quatro monstros dos pontos de caça (#239), depois dos dez de Tharn,
    /// com os valores provisórios de
    /// <c>docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md</c>; só
    /// eles têm <c>drops</c>, só com os dois tônicos e nunca com ouro.
    /// </summary>
    [Fact]
    public void Monsters_TheFourHuntingSpotMonstersAreThoseOfTheProposal()
    {
        Assert.Equal(14, TestGameData.Real.Monsters.Count);
        Assert.Equal(HuntingMonsterIds, TestGameData.Real.Monsters.Skip(10).Select(m => m.Id));

        Assert.Equal(
            new[]
            {
                new MonsterData(
                    "cavador-morto", "Cavador morto", 20, 24, MonsterBehavior.Aggressive,
                    new CharacterStats(60, 1, 14, 0, 6, 5, 2000, 1, 0, 0),
                    new CharacterStats(9, 0, 3, 0, 2, 2, 0, 0, 0, 0),
                    AttackType.Physical, 450, 4, 8, 12000, 20, 5),
                new MonsterData(
                    "capataz-morto", "Capataz morto", 23, 27, MonsterBehavior.Aggressive,
                    new CharacterStats(90, 1, 16, 0, 8, 6, 2200, 1, 0, 0),
                    new CharacterStats(11, 0, 3, 0, 2, 2, 0, 0, 0, 0),
                    AttackType.Physical, 450, 4, 8, 15000, 25, 6),
                new MonsterData(
                    "cavaleiro-morto", "Cavaleiro morto", 26, 30, MonsterBehavior.Aggressive,
                    new CharacterStats(200, 1, 24, 0, 14, 10, 1800, 1, 0, 0),
                    new CharacterStats(20, 0, 4, 0, 3, 3, 0, 0, 0, 0),
                    AttackType.Physical, 350, 6, 12, 30000, 60, 12, MinGroupSize: 3, MaxGroupSize: 4),
                new MonsterData(
                    "besteiro-morto", "Besteiro morto", 27, 30, MonsterBehavior.Aggressive,
                    new CharacterStats(140, 1, 26, 0, 10, 10, 2000, 5, 0, 0),
                    new CharacterStats(14, 0, 4, 0, 2, 2, 0, 0, 0, 0),
                    AttackType.Physical, 350, 7, 12, 30000, 50, 10, MinGroupSize: 2, MaxGroupSize: 3),
            },
            TestGameData.Real.Monsters.Skip(10).Select(m => m with { Drops = null, Appearance = null }));

        MonsterDropData[] Drops(string id) =>
            TestGameData.Real.TryGetMonster(id, out var m) ? [.. m.DropList] : throw new ArgumentException(id, nameof(id));

        Assert.Equal(
            [new MonsterDropData("tonico-de-cicatriz", 5, 1), new MonsterDropData("infusao-de-vigilia", 3, 1)],
            Drops("cavador-morto"));
        Assert.Equal(
            [new MonsterDropData("tonico-de-cicatriz", 8, 1), new MonsterDropData("infusao-de-vigilia", 5, 1)],
            Drops("capataz-morto"));
        Assert.Equal(
            [new MonsterDropData("tonico-de-cicatriz", 12, 2), new MonsterDropData("infusao-de-vigilia", 8, 2)],
            Drops("cavaleiro-morto"));
        Assert.Equal(
            [new MonsterDropData("tonico-de-cicatriz", 10, 2), new MonsterDropData("infusao-de-vigilia", 10, 2)],
            Drops("besteiro-morto"));

        Assert.Equal(HuntingMonsterIds, TestGameData.Real.Monsters.Where(m => m.Drops is not null).Select(m => m.Id));
        Assert.All(
            TestGameData.Real.Monsters.SelectMany(m => m.DropList),
            d => Assert.NotEqual("ouro", d.ItemId));
    }

    /// <summary>
    /// As fases dos dois chefes (tarefa 8.7), com os valores provisórios de
    /// <c>docs/design/2026-12-02-valores-provisorios-chefes.md</c>: Brask a 50%
    /// chama 2 Saqueadores nível 5 e usa a Fúria do Meio-Nome nele mesmo; o
    /// Arauto a 66% e a 33% chama 2 Mortos das Granjas nível 8 em cada.
    /// </summary>
    [Fact]
    public void Monsters_TheBossPhasesAreThoseOfTheProposal()
    {
        Assert.True(TestGameData.Real.TryGetMonster("brask-o-meio-nome", out var brask));
        Assert.Equal(
            [new BossPhaseData(50, "saqueador", 2, 5, "furia-do-meio-nome")],
            brask.PhaseList);
        // 6 desde a issue #148: o quadrado de perseguição cabe no carimbo do acampamento.
        Assert.Equal(6, brask.ChaseRadiusTiles);

        Assert.True(TestGameData.Real.TryGetMonster("arauto-cinzento", out var herald));
        Assert.Equal(
            [new BossPhaseData(66, "morto-das-granjas", 2, 8), new BossPhaseData(33, "morto-das-granjas", 2, 8)],
            herald.PhaseList);

        Assert.All(TestGameData.Real.Monsters.Where(m => !m.Boss), m => Assert.Empty(m.PhaseList));
    }

    /// <summary>
    /// Os comportamentos decididos saem dos dados: arqueiro ataca de longe,
    /// morto lento e resistente, guardião lento, forte e perto do santuário,
    /// lobo e saqueador em grupo, acólito mágico com as 2 skills.
    /// </summary>
    [Fact]
    public void Monsters_BehaviorsComeFromTheData()
    {
        MonsterData Get(string id) =>
            TestGameData.Real.TryGetMonster(id, out var m) ? m : throw new ArgumentException(id, nameof(id));

        var raider = Get("saqueador");
        var archer = Get("saqueador-arqueiro");
        var wolf = Get("lobo-das-colinas");
        var dead = Get("morto-das-granjas");
        var acolyte = Get("acolito-do-culto");
        var guardian = Get("guardiao-de-pedra");

        Assert.Equal(5, archer.StatsAt(archer.MinLevel).AttackRangeTiles);
        Assert.True(archer.StatsAt(5).AttackRangeTiles > raider.StatsAt(5).AttackRangeTiles);

        Assert.Equal(500, dead.StepDurationMs);
        Assert.True(dead.StepDurationMs > raider.StepDurationMs);
        Assert.True(dead.StatsAt(6).PhysicalDefense > raider.StatsAt(6).PhysicalDefense);

        Assert.Equal(550, guardian.StepDurationMs);
        Assert.True(guardian.StepDurationMs > raider.StepDurationMs);
        Assert.Equal(6, guardian.ChaseRadiusTiles);
        // Desde a issue #148, a regra "persegue mais longe que o Guardião" vale só
        // para os monstros comuns; os chefes perseguem pelo menos tanto quanto ele
        // (o Brask, com 6, não sai do acampamento do Vau).
        // A regra do ataque mais forte que o do Guardião vale entre os monstros de
        // Tharn; os dos pontos de caça (#239) são dos níveis 20 a 30 e ficam de fora.
        Assert.All(
            TestGameData.Real.Monsters.Where(m => !m.Boss && m.Id != guardian.Id),
            m => Assert.True(m.ChaseRadiusTiles > guardian.ChaseRadiusTiles, m.Id));
        Assert.All(
            TestGameData.Real.Monsters.Where(m => m.Boss),
            m => Assert.True(m.ChaseRadiusTiles >= guardian.ChaseRadiusTiles, m.Id));
        Assert.All(
            TharnMonsters().Where(m => !m.Boss && m.Id != guardian.Id),
            m => Assert.True(
                m.StatsAt(m.MaxLevel).PhysicalAttack < guardian.StatsAt(guardian.MinLevel).PhysicalAttack, m.Id));

        Assert.Equal((3, 4), (wolf.MinGroupSize, wolf.MaxGroupSize));
        Assert.Equal((2, 3), (raider.MinGroupSize, raider.MaxGroupSize));
        Assert.Equal(
            ["saqueador", "lobo-das-colinas", "cavaleiro-morto", "besteiro-morto"],
            TestGameData.Real.Monsters.Where(m => m.HasGroupSize).Select(m => m.Id));

        Assert.Equal(AttackType.Magic, acolyte.BasicAttack);
        Assert.Equal(["marca-da-fraqueza", "lanca-de-cinza"], acolyte.SkillIds);
        Assert.All(acolyte.SkillIds, id =>
        {
            Assert.True(TestGameData.Real.TryGetSkill(id, out var skill), id);
            Assert.True(skill.IsMonsterSkill, id);
        });
    }

    [Theory]
    [InlineData("saqueador-arqueiro", 4, 56, 21, 0, 6, 6, 35)]
    [InlineData("saqueador-arqueiro", 7, 77, 30, 0, 9, 9, 50)]
    [InlineData("lobo-das-colinas", 5, 72, 24, 0, 7, 7, 38)]
    [InlineData("lobo-das-colinas", 7, 88, 30, 0, 9, 9, 48)]
    [InlineData("morto-das-granjas", 6, 140, 29, 0, 16, 10, 65)]
    [InlineData("morto-das-granjas", 8, 164, 35, 0, 20, 12, 79)]
    [InlineData("acolito-do-culto", 7, 87, 0, 32, 10, 20, 70)]
    [InlineData("acolito-do-culto", 10, 108, 0, 41, 13, 26, 91)]
    [InlineData("guardiao-de-pedra", 8, 232, 48, 0, 22, 20, 103)]
    [InlineData("guardiao-de-pedra", 10, 264, 56, 0, 26, 24, 121)]
    [InlineData("brask-o-meio-nome", 5, 260, 22, 0, 12, 6, 150)]
    [InlineData("arauto-cinzento", 10, 1200, 0, 50, 22, 26, 600)]
    [InlineData("cavador-morto", 20, 231, 71, 0, 44, 43, 115)]
    [InlineData("capataz-morto", 27, 376, 94, 0, 60, 58, 181)]
    [InlineData("cavaleiro-morto", 28, 740, 132, 0, 95, 91, 384)]
    [InlineData("besteiro-morto", 30, 546, 142, 0, 68, 68, 340)]
    public void Monsters_NewOnesStatsAndExperienceAtLevel(
        string id, int level, int maxHp, int physicalAttack, int magicAttack, int physicalDefense, int magicDefense, long experience)
    {
        Assert.True(TestGameData.Real.TryGetMonster(id, out var monster));
        Assert.InRange(level, monster.MinLevel, monster.MaxLevel);

        var stats = monster.StatsAt(level);

        Assert.Equal(
            (maxHp, physicalAttack, magicAttack, physicalDefense, magicDefense),
            (stats.MaxHp, stats.PhysicalAttack, stats.MagicAttack, stats.PhysicalDefense, stats.MagicDefense));
        Assert.Equal(experience, monster.ExperienceAt(level));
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
    /// Os itens de exemplo de <c>docs/design/2026-12-02-valores-provisorios-itens.md</c>
    /// e os de missão continuam iguais e na mesma ordem relativa; desde a 8.6
    /// não são os únicos (os sets e armas da região estão em <see cref="EquipmentSetsTests"/>).
    /// </summary>
    [Fact]
    public void Items_KeepTheProvisionalExamples()
    {
        ItemData Equip(
            string id, string name, EquipmentSlot slot, string[] classes, int level, bool twoHanded, ItemBonuses bonuses, ItemVisual visual) =>
            new(id, name, ItemType.Equipment, false, 1, new EquipmentData(slot, classes, level, twoHanded, bonuses, visual));

        // Peças e cores do boneco: docs/design/2026-12-02-valores-provisorios-boneco.md.
        string[] all = ["dk", "arqueiro", "mago", "healer"];
        ItemData[] expected =
            [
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

                // Itens das missões da região (tarefa 8.5), que seguem na cadeia
                // única (#222): docs/design/2026-12-03-valores-provisorios-cadeia-principal.md.
                new ItemData("erva-de-cicatriz", "Erva-de-cicatriz", ItemType.Quest, true, 20),
                new ItemData("ferro-saqueado", "Ferro Saqueado", ItemType.Quest, true, 20),
                new ItemData("insignia-do-vigia", "Insígnia do Vigia", ItemType.Quest, false, 1),
                new ItemData("caixa-de-cartas", "Caixa de Cartas", ItemType.Quest, false, 1),
                new ItemData("nucleo-de-guardiao", "Núcleo de Guardião", ItemType.Quest, true, 20),
                new ItemData("junco-do-vau", "Feixe de Junco", ItemType.Quest, true, 20),
                new ItemData("espiga-das-granjas", "Espiga das Granjas", ItemType.Quest, true, 20),
            ];

        var ids = expected.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(expected, TestGameData.Real.Items.Where(i => ids.Contains(i.Id)));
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
