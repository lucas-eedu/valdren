using Valdren.Server;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.Persistence;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;
using Valdren.Shared.Skills;
using Valdren.Shared.Stats;

namespace Valdren.Tests;

/// <summary>
/// Skill inicial da classe (#230): todo personagem novo nasce com ela
/// aprendida e no espaço 1 da barra; o personagem antigo a recebe ao entrar;
/// os mestres não a oferecem; e ela basta para matar o mob inicial. Valores
/// provisórios em <c>docs/design/2026-12-04-valores-provisorios-skill-inicial.md</c>.
/// </summary>
public class StartingSkillTests
{
    private const string ZoneId = "zona-da-skill-inicial";
    private const int Tick = 50;

    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeClock _clock = new();
    private readonly RecordingSessionControl _sessions = new();
    private readonly EntityIdAllocator _ids = new();

    private static SkillData Real(string id) =>
        TestGameData.Real.TryGetSkill(id, out var skill) ? skill : throw new ArgumentException(id, nameof(id));

    // Conteúdo

    [Theory]
    [InlineData("dk", "talho-firme")]
    [InlineData("arqueiro", "flecha-certeira")]
    [InlineData("mago", "seta-de-brasa")]
    [InlineData("healer", "lampejo-do-cetro")]
    public void Content_EachClassHasItsStartingSkill_Level1_EnemyTarget_WithDamage(string classId, string skillId)
    {
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        Assert.Equal(skillId, cls.StartingSkill);

        var skill = TestGameData.Real.StartingSkillOf(classId);
        Assert.NotNull(skill);
        Assert.Equal(skillId, skill.Id);
        Assert.Equal(classId, skill.ClassId);
        Assert.Equal(1, skill.RequiredLevel);
        Assert.Equal(SkillTargetType.Enemy, skill.TargetType);
        Assert.Contains(skill.Effects, e => e.Type == SkillEffectType.Damage);
        Assert.True(TestGameData.Real.IsStartingSkill(skillId));
    }

    [Fact]
    public void Content_OnlyTheFourStartingSkillsAreStartingSkills()
    {
        Assert.Equal(
            ["talho-firme", "flecha-certeira", "seta-de-brasa", "lampejo-do-cetro"],
            TestGameData.Real.Skills.Where(s => TestGameData.Real.IsStartingSkill(s.Id)).Select(s => s.Id));
        Assert.Null(TestGameData.Real.StartingSkillOf("guerreiro"));
        Assert.Null(TestGameData.Real.StartingSkillOf(null));
    }

    // Mestres

    [Theory]
    [InlineData("bram-inicio", "dk")]
    [InlineData("kaela-inicio", "arqueiro")]
    [InlineData("velmor-inicio", "mago")]
    [InlineData("ilsa-inicio", "healer")]
    public void Masters_DoNotOfferTheStartingSkill_AndTheFirstChoiceTeachesAnotherSkillOfTheClass(
        string nodeId, string classId)
    {
        Assert.True(TestGameData.Real.TryGetDialog(nodeId, out var node));
        var starting = TestGameData.Real.StartingSkillOf(classId);
        Assert.NotNull(starting);

        Assert.DoesNotContain(node.Choices, c => c.SkillId == starting.Id);

        var first = node.Choices[0];
        Assert.Equal(DialogActionIds.TeachSkill, first.ActionId);
        Assert.NotEqual(starting.Id, first.SkillId);
        Assert.Equal(classId, Real(first.SkillId!).ClassId);
    }

    // Barra

    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void Bar_TheStartingSkillIsInSlot1_AloneOrWithTheOthersOfTheClass(string classId)
    {
        var starting = TestGameData.Real.StartingSkillOf(classId);
        Assert.NotNull(starting);
        var others = TestGameData.Real.Skills.Where(s => s.ClassId == classId && s.Id != starting.Id).Select(s => s.Id);

        foreach (var learned in new[] { new[] { starting.Id }, others.Reverse().Append(starting.Id).ToArray() })
        {
            var bar = new ClientActionBar(TestGameData.Real);
            bar.SetLearned(learned);
            bar.Apply(new ActionBarState(ActionBar.DefaultFor(TestGameData.Real, classId, learned).ToEntries()));

            Assert.Equal(starting, bar.SkillAt(0));
            Assert.Equal(
                new ActionBarAction(ActionBarActionKind.UseOnEntity, starting, 42),
                bar.Press(0, 7, 42, EntityKind.Monster));
        }
    }

    [Fact]
    public void Bar_Healer_TheStartingSkillComesBeforeTheHealOfTheSameLevel()
    {
        var bar = ActionBar.DefaultFor(TestGameData.Real, "healer", ["toque-de-alivio", "lampejo-do-cetro"]);

        Assert.Equal("lampejo-do-cetro", bar.SlotAt(0).RefId);
        Assert.Equal("toque-de-alivio", bar.SlotAt(1).RefId);
    }

    // Combate

    /// <summary>
    /// Pior caso dos mobs iniciais: coelho-de-chifre no nível 2 (36 de vida), a
    /// 2 tiles, com o sorteio na menor variação (−10 %). Só a skill inicial, sem
    /// ataque básico: morre em no máximo 10 usos, sem faltar mana.
    /// </summary>
    [Theory]
    [InlineData("dk")]
    [InlineData("arqueiro")]
    [InlineData("mago")]
    [InlineData("healer")]
    public void Combat_Level1WithOnlyTheStartingSkill_KillsALevel2HornedRabbit(string classId)
    {
        var zone = new Zone(
            ZoneId, MonsterTestWorld.Open(40, 20), 5, 5, _clock, _sessions, ids: _ids, random: new FixedCombatRandom(0));
        Assert.True(TestGameData.Real.TryGetClass(classId, out var cls));
        var starting = TestGameData.Real.StartingSkillOf(classId);
        Assert.NotNull(starting);
        var stats = StatCalculator.Compute(cls, 1);
        var combat = new PlayerCombatant(
            1, stats, Vitals.FromStats(stats, null), cls.BasicAttack, cls.Id, LearnedSkills: [starting.Id]);
        zone.JoinAt(1, "Ana", 5, 5, combat);

        Assert.True(TestGameData.Real.TryGetMonster("coelho-de-chifre", out var rabbit));
        var rabbitStats = rabbit.StatsAt(2);
        Assert.Equal(36, rabbitStats.MaxHp);
        var target = zone.AddCreature(EntityKind.Monster, rabbit.Name, 2, 7, 5, rabbitStats);

        bool Dead() => !zone.TryGetEntityById(target, out var info) || info.CurrentHp <= 0;

        var uses = 0;
        while (!Dead() && uses < 10)
        {
            zone.UseSkill(1, starting, starting.Id, target);
            uses++;

            // Avança até a recarga vencer (e o projétil, se houver, chegar).
            for (var elapsed = 0; elapsed <= starting.CooldownMs; elapsed += Tick)
            {
                _clock.Advance(TimeSpan.FromMilliseconds(Tick));
                zone.Step();
            }
        }

        Assert.True(Dead(), $"{classId}: o coelho não morreu em {uses} usos");
        Assert.Empty(_sessions.SentTo(1).OfType<SkillRejected>());
        Assert.Equal(uses, _sessions.SentTo(1).OfType<SkillUsed>().Count());
    }

    // Criação e correção na entrada

    private static CharacterService Service(FakeCharacterRepository repository, StringWriter log, GameData? data = null) =>
        new(repository, new CharacterSaver(repository, TextWriter.Null), data ?? TestGameData.Real, "vila-de-tharn", 1, 1, log, () => Now);

    private static async Task<long> AddRawAsync(FakeCharacterRepository repository, string classId, int level = 1)
    {
        var character = new Character
        {
            AccountId = 7,
            Name = "Velho",
            NormalizedName = "VELHO",
            ClassId = classId,
            Level = level,
            ZoneId = "vila-de-tharn",
            CreatedAt = Now,
            LastSeenAt = Now,
        };
        Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));
        return character.Id;
    }

    [Theory]
    [InlineData("dk", "talho-firme")]
    [InlineData("arqueiro", "flecha-certeira")]
    [InlineData("mago", "seta-de-brasa")]
    [InlineData("healer", "lampejo-do-cetro")]
    public async Task Create_SavesTheStartingSkill_AndEnterReturnsIt(string classId, string skillId)
    {
        var repository = new FakeCharacterRepository();
        var service = Service(repository, new StringWriter());

        Assert.True((await service.CreateAsync(7, "Aldric", classId)).Success);
        var id = Assert.Single(repository.Characters).Id;
        Assert.Equal([skillId], repository.SkillsOf(id));

        var outcome = await service.EnterAsync(7, "Aldric");
        Assert.True(outcome.Success);
        Assert.Equal([skillId], outcome.Character!.LearnedSkills!);
    }

    [Fact]
    public async Task Enter_OldCharacterWithoutSkills_GetsTheStartingSkill_WithoutLogAndWithoutSaving()
    {
        var repository = new FakeCharacterRepository();
        var log = new StringWriter();
        var service = Service(repository, log);
        var id = await AddRawAsync(repository, "dk");

        var outcome = await service.EnterAsync(7, "Velho");

        Assert.True(outcome.Success);
        Assert.Equal(["talho-firme"], outcome.Character!.LearnedSkills!);
        Assert.Empty(log.ToString());
        Assert.Empty(repository.SkillsOf(id));
        Assert.Empty(repository.Saved);
    }

    [Fact]
    public async Task Enter_CharacterWithTheStartingSkillAndOthers_DoesNotGetItTwice()
    {
        var repository = new FakeCharacterRepository();
        var service = Service(repository, new StringWriter());
        var id = await AddRawAsync(repository, "dk", level: 5);
        repository.SetSkills(id, "talho-firme", "postura-de-muralha");

        var outcome = await service.EnterAsync(7, "Velho");

        Assert.True(outcome.Success);
        Assert.Equal(["postura-de-muralha", "talho-firme"], outcome.Character!.LearnedSkills!);
    }

    [Fact]
    public async Task Enter_CharacterWithAnotherSkillButNotTheStartingOne_GetsBothInOrdinalOrder()
    {
        var repository = new FakeCharacterRepository();
        var service = Service(repository, new StringWriter());
        var id = await AddRawAsync(repository, "healer", level: 10);
        repository.SetSkills(id, "toque-de-alivio");

        var outcome = await service.EnterAsync(7, "Velho");

        Assert.True(outcome.Success);
        Assert.Equal(["lampejo-do-cetro", "toque-de-alivio"], outcome.Character!.LearnedSkills!);
        Assert.Equal(["toque-de-alivio"], repository.SkillsOf(id));
    }

    [Fact]
    public async Task Enter_ClassWithoutStartingSkill_GetsNothingNew()
    {
        var stats = new CharacterStats(50, 20, 1, 1, 1, 1, 1000, 1, 10, 10);
        var data = new GameData(
            [new ClassData("guerreiro", "Guerreiro", "Papel", "Arma", stats, CharacterStats.Zero)],
            [],
            skills: TestGameData.Real.Skills,
            appearance: TestGameData.Real.Appearance);
        var repository = new FakeCharacterRepository();
        var log = new StringWriter();
        var service = Service(repository, log, data);
        await AddRawAsync(repository, "guerreiro");

        var outcome = await service.EnterAsync(7, "Velho");

        Assert.True(outcome.Success);
        Assert.Empty(outcome.Character!.LearnedSkills!);
        Assert.Empty(log.ToString());
    }

    [Fact]
    public async Task Create_ClassWithoutStartingSkill_SavesNoSkill()
    {
        var stats = new CharacterStats(50, 20, 1, 1, 1, 1, 1000, 1, 10, 10);
        var data = new GameData(
            [new ClassData("guerreiro", "Guerreiro", "Papel", "Arma", stats, CharacterStats.Zero)],
            [],
            appearance: TestGameData.Real.Appearance);
        var repository = new FakeCharacterRepository();
        var service = Service(repository, new StringWriter(), data);

        Assert.True((await service.CreateAsync(7, "Aldric", "guerreiro", CharacterLookDefaults.Look)).Success);

        Assert.Empty(repository.SkillsOf(Assert.Single(repository.Characters).Id));
    }

    /// <summary>
    /// Entrada já corrigida pelo <see cref="CharacterService"/> (o
    /// <see cref="FakeCharacterRequests"/> não passa por ele): a skill inicial
    /// chega ao cliente na entrada e vai para a cópia de salvamento.
    /// </summary>
    [Fact]
    public void GameStep_TheStartingSkillFromTheEntryGoesToTheSnapshot()
    {
        var commands = new CommandQueue();
        var accounts = new FakeAccountAuthenticator(commands);
        var characters = new FakeCharacterRequests(commands);
        var gate = new HandshakeGate(_clock, _sessions, accounts, characters);
        var zone = new Zone(ZoneId, MonsterTestWorld.Open(20, 20), 5, 5, _clock, _sessions, ids: _ids);
        var world = new GameWorld([zone], ZoneId, TextWriter.Null);
        var saver = new RecordingSnapshotSink();
        var step = new GameStep(commands, gate, world, saver, _clock, TestGameData.Real, _sessions);

        void Send(IMessage message) => Assert.True(commands.TryWrite(IncomingCommand.Received(1, message)));
        void Run()
        {
            _clock.Advance(TimeSpan.FromMilliseconds(Tick));
            step.Run();
        }

        characters.Seed(accounts.IdOf("Ana"), "Ana", ZoneId, 5, 5, learnedSkills: ["talho-firme"]);
        Assert.True(commands.TryWrite(IncomingCommand.Connected(1)));
        Send(new ClientHello(Protocol.Version));
        Send(new LoginRequest("Ana", FakeAccountAuthenticator.GoodPassword));
        Run();
        Send(new EnterWorldRequest("Ana"));
        Run();

        Assert.Contains(new LearnedSkills(["talho-firme"]), _sessions.SentTo(1));
        Assert.True(step.Online.TryGet(1, out var online));
        Assert.Equal(["talho-firme"], online.LearnedSkills);

        Assert.True(commands.TryWrite(IncomingCommand.Disconnected(1, "saiu")));
        Run();
        Assert.Equal(["talho-firme"], Assert.Single(saver.Submitted).LearnedSkills);
    }
}
