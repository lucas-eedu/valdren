using Valdren.Shared.Combat;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Carga de <c>data/skills.json</c> pelo <see cref="GameDataLoader"/>: as
/// skills de teste e cada recusa do formato (campos da skill, alcance e raio
/// por tipo de alvo, efeitos e compatibilidade com o alvo).
/// </summary>
public class SkillDataLoaderTests
{
    private const string DamageEffect = """{ "type": "dano", "attackType": "fisico", "power": 5, "attackPercent": 100 }""";
    private const string HealEffect = """{ "type": "cura", "power": 10, "attackPercent": 50 }""";
    private const string BuffEffect = """{ "type": "buff", "stat": "physicalAttack", "mode": "valor", "value": 5, "durationMs": 1000 }""";
    private const string DebuffEffect = """{ "type": "debuff", "stat": "stepDurationMs", "mode": "porcentagem", "value": 50, "durationMs": 1000 }""";

    /// <summary>
    /// Uma skill <c>golpe</c> do DK (inimigo, alcance 1, um dano), trocando
    /// ou tirando campos. Os valores são o JSON cru.
    /// </summary>
    private static string SkillJson(string? omit = null, params (string Field, string Value)[] overrides)
    {
        (string Field, string Value)[] fields =
        [
            ("id", "\"golpe\""),
            ("name", "\"Golpe\""),
            ("description", "\"Um golpe.\""),
            ("classId", "\"dk\""),
            ("requiredLevel", "1"),
            ("manaCost", "10"),
            ("cooldownMs", "1000"),
            ("rangeTiles", "1"),
            ("targetType", "\"inimigo\""),
            ("areaRadiusTiles", "0"),
            ("effects", $"[ {DamageEffect} ]"),
        ];
        var values = fields
            .Where(f => f.Field != omit)
            .Select(f => overrides.FirstOrDefault(x => x.Field == f.Field) is { Field: not null } hit ? hit : f)
            .Concat(overrides.Where(o => !fields.Any(f => f.Field == o.Field)))
            .Select(f => $"\"{f.Field}\": {f.Value}");
        return $$"""{ "provisorio": true, "skills": [ { {{string.Join(", ", values)}} } ] }""";
    }

    private static GameDataLoadResult Load(string skillsJson) => GameDataLoader.Load(TestSkills.Files(skillsJson));

    private static string[] Messages(GameDataLoadResult result) => result.Errors.Select(e => e.ToString()).ToArray();

    private static string SingleError(GameDataLoadResult result)
    {
        Assert.False(result.Success);
        return Assert.Single(Messages(result));
    }

    // Carga

    [Fact]
    public void TestSkills_LoadInFileOrder()
    {
        Assert.Equal(
            ["golpe-teste", "forca-teste", "area-teste", "lentidao-teste", "fraqueza-teste", "cura-teste", "protecao-teste"],
            TestSkills.Data.Skills.Select(s => s.Id));
    }

    [Fact]
    public void TestSkills_CoverEveryTargetAndEffectType()
    {
        var skills = TestSkills.Data.Skills;

        Assert.Equal(Enum.GetValues<SkillTargetType>().Order(), skills.Select(s => s.TargetType).Distinct().Order());
        Assert.Equal(Enum.GetValues<SkillEffectType>().Order(), skills.SelectMany(s => s.Effects).Select(e => e.Type).Distinct().Order());
        Assert.Contains(skills.SelectMany(s => s.Effects), e => e.Mode == StatModifierMode.Percent && e.HasDuration);
        Assert.Contains(skills.SelectMany(s => s.Effects), e => e.Mode == StatModifierMode.Value && e.HasDuration);
        Assert.Contains(skills.SelectMany(s => s.Effects), e => e.Stat == ModifiedStat.StepDurationMs && e.HasDuration);
    }

    [Fact]
    public void Load_BuildsSkillAndEffects()
    {
        var golpe = TestSkills.Get("golpe-teste");
        Assert.Equal(
            ("golpe-teste", "Golpe de teste", "Skill de teste: dano físico num inimigo.", "dk", 1, 10, 3000, 1, SkillTargetType.Enemy, 0),
            (golpe.Id, golpe.Name, golpe.Description, golpe.ClassId, golpe.RequiredLevel, golpe.ManaCost, golpe.CooldownMs, golpe.RangeTiles, golpe.TargetType, golpe.AreaRadiusTiles));
        Assert.Equal(
            new SkillEffectData(SkillEffectType.Damage, AttackType.Physical, 5, 100),
            Assert.Single(TestSkills.Get("golpe-teste").Effects));
        Assert.Equal(
            [
                new SkillEffectData(SkillEffectType.Buff, Stat: ModifiedStat.PhysicalAttack, Mode: StatModifierMode.Value, Value: 8, DurationMs: 5000),
                new SkillEffectData(SkillEffectType.Buff, Stat: ModifiedStat.MaxHp, Mode: StatModifierMode.Percent, Value: 50, DurationMs: 5000),
            ],
            TestSkills.Get("forca-teste").Effects);
        Assert.Equal(
            new SkillEffectData(SkillEffectType.Heal, Power: 10, AttackPercent: 100),
            Assert.Single(TestSkills.Get("cura-teste").Effects));
        Assert.Equal(1, TestSkills.Get("area-teste").AreaRadiusTiles);
        Assert.True(TestSkills.Get("area-teste").IsOffensive);
        Assert.False(TestSkills.Get("cura-teste").IsOffensive);
    }

    [Fact]
    public void UnlockedSkills_AreTheClassSkillsUpToTheLevelInFileOrder()
    {
        Assert.Equal(["golpe-teste", "forca-teste"], TestSkills.Data.UnlockedSkills("dk", 1).Select(s => s.Id));
        Assert.Equal(["cura-teste"], TestSkills.Data.UnlockedSkills("healer", 4).Select(s => s.Id));
        Assert.Equal(["cura-teste", "protecao-teste"], TestSkills.Data.UnlockedSkills("healer", 5).Select(s => s.Id));
        Assert.Empty(TestSkills.Data.UnlockedSkills("arqueiro", 30));
        Assert.Empty(TestSkills.Data.UnlockedSkills(null, 30));
        Assert.Empty(TestSkills.Data.UnlockedSkills("DK", 30));
    }

    [Fact]
    public void IsUnlocked_NeedsTheClassAndTheLevel()
    {
        var cura = TestSkills.Get("cura-teste");
        var protecao = TestSkills.Get("protecao-teste");

        Assert.True(GameData.IsUnlocked(cura, "healer", 1));
        Assert.False(GameData.IsUnlocked(protecao, "healer", 4));
        Assert.True(GameData.IsUnlocked(protecao, "healer", 5));
        Assert.False(GameData.IsUnlocked(cura, "dk", 30));
        Assert.False(GameData.IsUnlocked(cura, null, 30));
    }

    [Fact]
    public void TryGetSkill_FindsByExactId()
    {
        Assert.True(TestSkills.Data.TryGetSkill("golpe-teste", out _));
        Assert.False(TestSkills.Data.TryGetSkill("Golpe-teste", out _));
        Assert.False(TestSkills.Data.TryGetSkill(null, out _));
    }

    [Fact]
    public void ValidSkill_Loads()
    {
        var result = Load(SkillJson());

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.Equal("golpe", Assert.Single(result.Data.Skills).Id);
    }

    [Fact]
    public void SkillsSpec_ComesBeforeItemsAndHasTheFields()
    {
        Assert.Same(GameDataLoader.SkillsSpec, GameDataLoader.DefaultSpecs[3]);
        Assert.Same(GameDataLoader.ItemsSpec, GameDataLoader.DefaultSpecs[4]);
        Assert.Equal(
            ["name", "description", "classId", "requiredLevel", "manaCost", "cooldownMs", "rangeTiles", "targetType", "areaRadiusTiles", "effects"],
            GameDataLoader.SkillsSpec.Fields.Select(f => f.Name));
        Assert.All(
            GameDataLoader.SkillsSpec.Fields,
            f => Assert.Equal(f.Name != "classId", f.Required));
        Assert.Equal(DataFieldKind.ObjectList, GameDataLoader.SkillsSpec.Fields[^1].Kind);
    }

    // Campos da skill

    [Theory]
    [InlineData("name")]
    [InlineData("description")]
    [InlineData("requiredLevel")]
    [InlineData("manaCost")]
    [InlineData("cooldownMs")]
    [InlineData("rangeTiles")]
    [InlineData("targetType")]
    [InlineData("areaRadiusTiles")]
    [InlineData("effects")]
    public void MissingField_IsRefused(string field)
    {
        Assert.Equal($"skills.json: golpe: {field}: campo obrigatório ausente", SingleError(Load(SkillJson(omit: field))));
    }

    [Theory]
    [InlineData("name", "\"\"", "texto vazio")]
    [InlineData("description", "3", "esperado texto, veio número")]
    [InlineData("requiredLevel", "0", "0 é menor que o mínimo 1")]
    [InlineData("requiredLevel", "31", "31 é maior que o máximo 30")]
    [InlineData("manaCost", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("cooldownMs", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("rangeTiles", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("areaRadiusTiles", "-1", "-1 é menor que o mínimo 0")]
    [InlineData("targetType", "\"grupo\"", "valor 'grupo' não é proprio, aliado, inimigo nem area_no_chao")]
    [InlineData("classId", "\"guerreiro\"", "id 'guerreiro' não existe em classes.json")]
    [InlineData("effects", "[]", "lista vazia")]
    [InlineData("effects", "{}", "esperado lista de objetos, veio objeto")]
    [InlineData("effects", "[ \"dano\" ]", "esperado lista de objetos, veio texto em [0]")]
    public void InvalidFieldValue_IsRefused(string field, string value, string message)
    {
        Assert.Equal($"skills.json: golpe: {field}: {message}", SingleError(Load(SkillJson(null, (field, value)))));
    }

    // Skill de monstro (sem classId)

    [Fact]
    public void MonsterSkill_WithoutClassId_LoadsWithNullClass()
    {
        var result = Load(SkillJson("classId", ("manaCost", "0")));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        var skill = Assert.Single(result.Data.Skills);
        Assert.Null(skill.ClassId);
        Assert.True(skill.IsMonsterSkill);
        Assert.Empty(result.Data.UnlockedSkills(null, 30));
        Assert.Empty(result.Data.UnlockedSkills("dk", 30));
    }

    [Fact]
    public void MonsterSkill_WithManaCost_IsRefused()
    {
        Assert.Equal(
            "skills.json: golpe: manaCost: skill de monstro (sem classId) precisa de manaCost 0, veio 5",
            SingleError(Load(SkillJson("classId", ("manaCost", "5")))));
    }

    [Fact]
    public void MonsterSkill_WithAllyTarget_IsRefused()
    {
        (string, string)[] overrides =
        [
            ("manaCost", "0"),
            ("targetType", "\"aliado\""),
            ("rangeTiles", "1"),
            ("effects", $"[ {HealEffect} ]"),
        ];

        Assert.Equal(
            "skills.json: golpe: targetType: skill de monstro (sem classId) só aceita os alvos inimigo, area_no_chao e proprio, veio aliado",
            SingleError(Load(SkillJson("classId", overrides))));
    }

    [Theory]
    [InlineData("proprio", "0", "0", BuffEffect, SkillTargetType.Self)]
    [InlineData("area_no_chao", "3", "1", DamageEffect, SkillTargetType.GroundArea)]
    public void MonsterSkill_WithSelfBuffOrGroundAreaDamage_IsAccepted(
        string target, string range, string radius, string effect, SkillTargetType expected)
    {
        (string, string)[] overrides =
        [
            ("manaCost", "0"),
            ("targetType", $"\"{target}\""),
            ("rangeTiles", range),
            ("effects", $"[ {effect} ]"),
            ("areaRadiusTiles", radius),
        ];

        var result = Load(SkillJson("classId", overrides));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        var skill = Assert.Single(result.Data.Skills);
        Assert.True(skill.IsMonsterSkill);
        Assert.Equal(expected, skill.TargetType);
    }

    [Fact]
    public void UnknownField_IsRefused()
    {
        Assert.Equal("skills.json: golpe: icone: campo desconhecido", SingleError(Load(SkillJson(null, ("icone", "\"x\"")))));
    }

    [Fact]
    public void LevelAtTheLimits_IsAccepted()
    {
        Assert.True(Load(SkillJson(null, ("requiredLevel", "30"))).Success);
        Assert.True(Load(SkillJson(null, ("requiredLevel", "1"), ("manaCost", "0"), ("cooldownMs", "0"))).Success);
    }

    // Alcance e raio por tipo de alvo

    [Fact]
    public void SelfWithRange_IsRefused()
    {
        var result = Load(SkillJson(null, ("targetType", "\"proprio\""), ("rangeTiles", "2"), ("effects", $"[ {BuffEffect} ]")));

        Assert.Equal("skills.json: golpe: rangeTiles: o alvo proprio precisa de alcance 0, veio 2", SingleError(result));
    }

    [Theory]
    [InlineData("inimigo", DamageEffect)]
    [InlineData("aliado", HealEffect)]
    public void TargetWithRangeZero_IsRefused(string target, string effect)
    {
        var result = Load(SkillJson(null, ("targetType", $"\"{target}\""), ("rangeTiles", "0"), ("effects", $"[ {effect} ]")));

        Assert.Equal($"skills.json: golpe: rangeTiles: o alvo {target} precisa de alcance pelo menos 1, veio 0", SingleError(result));
    }

    [Fact]
    public void AreaWithRadiusZero_IsRefused()
    {
        var result = Load(SkillJson(null, ("targetType", "\"area_no_chao\""), ("rangeTiles", "5")));

        Assert.Equal("skills.json: golpe: areaRadiusTiles: o alvo area_no_chao precisa de raio pelo menos 1, veio 0", SingleError(result));
    }

    [Fact]
    public void RadiusOutsideArea_IsRefused()
    {
        var result = Load(SkillJson(null, ("areaRadiusTiles", "2")));

        Assert.Equal(
            "skills.json: golpe: areaRadiusTiles: só o alvo area_no_chao tem raio; o alvo inimigo precisa de 0, veio 2",
            SingleError(result));
    }

    [Fact]
    public void EachTargetTypeWithFittingEffects_IsAccepted()
    {
        Assert.True(Load(SkillJson(null, ("targetType", "\"proprio\""), ("rangeTiles", "0"), ("effects", $"[ {HealEffect}, {BuffEffect} ]"))).Success);
        Assert.True(Load(SkillJson(null, ("targetType", "\"aliado\""), ("effects", $"[ {HealEffect}, {BuffEffect} ]"))).Success);
        Assert.True(Load(SkillJson(null, ("targetType", "\"inimigo\""), ("effects", $"[ {DamageEffect}, {DebuffEffect} ]"))).Success);
        Assert.True(Load(SkillJson(null, ("targetType", "\"area_no_chao\""), ("areaRadiusTiles", "2"), ("effects", $"[ {DamageEffect}, {DebuffEffect} ]"))).Success);
    }

    // Efeitos

    private static string Effects(params string[] effects) => $"[ {string.Join(", ", effects)} ]";

    private static string EffectError(string effects, string target = "inimigo") =>
        SingleError(Load(SkillJson(
            null,
            ("targetType", $"\"{target}\""),
            ("rangeTiles", target == "proprio" ? "0" : "1"),
            ("effects", effects))));

    [Fact]
    public void EffectWithoutType_IsRefused()
    {
        Assert.Equal(
            "skills.json: golpe: effects[1].type: campo obrigatório ausente",
            EffectError(Effects(DamageEffect, """{ "power": 3 }""")));
    }

    [Theory]
    [InlineData("\"veneno\"", "valor 'veneno' não é dano, cura, buff nem debuff")]
    [InlineData("1", "esperado texto, veio número")]
    public void UnknownEffectType_IsRefused(string type, string message)
    {
        Assert.Equal($"skills.json: golpe: effects[0].type: {message}", EffectError(Effects($$"""{ "type": {{type}} }""")));
    }

    [Theory]
    [InlineData("""{ "type": "dano", "attackType": "fisico", "power": 5 }""", "effects[0].attackPercent")]
    [InlineData("""{ "type": "dano", "power": 5, "attackPercent": 0 }""", "effects[0].attackType")]
    [InlineData("""{ "type": "debuff", "stat": "maxHp", "mode": "valor", "value": -5 }""", "effects[0].durationMs")]
    [InlineData("""{ "type": "debuff", "mode": "valor", "value": -5, "durationMs": 500 }""", "effects[0].stat")]
    public void MissingEffectField_IsRefused(string effect, string field)
    {
        Assert.Equal($"skills.json: golpe: {field}: campo obrigatório ausente", EffectError(Effects(effect)));
    }

    [Theory]
    [InlineData("""{ "type": "dano", "attackType": "fisico", "power": 5, "attackPercent": 0, "stat": "maxHp" }""", "effects[0].stat")]
    [InlineData("""{ "type": "debuff", "stat": "maxHp", "mode": "valor", "value": -5, "durationMs": 500, "power": 1 }""", "effects[0].power")]
    [InlineData("""{ "type": "dano", "attackType": "fisico", "power": 5, "attackPercent": 0, "cor": "azul" }""", "effects[0].cor")]
    public void FieldOutsideEffectType_IsRefused(string effect, string field)
    {
        Assert.Equal($"skills.json: golpe: {field}: campo desconhecido", EffectError(Effects(effect)));
    }

    [Fact]
    public void RepeatedEffectField_IsRefused()
    {
        Assert.Equal(
            "skills.json: golpe: effects[0].power: campo repetido",
            EffectError(Effects("""{ "type": "dano", "attackType": "fisico", "power": 5, "power": 6, "attackPercent": 0 }""")));
    }

    [Theory]
    [InlineData("""{ "type": "debuff", "stat": "sorte", "mode": "valor", "value": -5, "durationMs": 500 }""", "effects[0].stat", "valor 'sorte' não é maxHp, maxMp, physicalAttack, magicAttack, physicalDefense, magicDefense, attackIntervalMs, attackRangeTiles, hpRegenTenths, mpRegenTenths nem stepDurationMs")]
    [InlineData("""{ "type": "debuff", "stat": "maxHp", "mode": "fixo", "value": -5, "durationMs": 500 }""", "effects[0].mode", "valor 'fixo' não é valor nem porcentagem")]
    [InlineData("""{ "type": "dano", "attackType": "misto", "power": 5, "attackPercent": 0 }""", "effects[0].attackType", "valor 'misto' não é fisico nem magico")]
    [InlineData("""{ "type": "debuff", "stat": "maxHp", "mode": "valor", "value": 0, "durationMs": 500 }""", "effects[0].value", "0 não muda o atributo")]
    [InlineData("""{ "type": "debuff", "stat": "maxHp", "mode": "porcentagem", "value": -101, "durationMs": 500 }""", "effects[0].value", "-101 é menor que o mínimo -100 em porcentagem")]
    [InlineData("""{ "type": "debuff", "stat": "maxHp", "mode": "valor", "value": -5, "durationMs": 99 }""", "effects[0].durationMs", "99 é menor que o mínimo 100")]
    [InlineData("""{ "type": "dano", "attackType": "fisico", "power": -1, "attackPercent": 0 }""", "effects[0].power", "-1 é menor que o mínimo 0")]
    [InlineData("""{ "type": "dano", "attackType": "fisico", "power": 1, "attackPercent": 1.5 }""", "effects[0].attackPercent", "esperado número inteiro, veio 1.5")]
    public void InvalidEffectValue_IsRefused(string effect, string field, string message)
    {
        Assert.Equal($"skills.json: golpe: {field}: {message}", EffectError(Effects(effect)));
    }

    [Fact]
    public void ValueModeAllowsBelowMinusHundred_AndPercentAtMinusHundredIsAccepted()
    {
        Assert.True(Load(SkillJson(null, ("effects", Effects("""{ "type": "debuff", "stat": "maxHp", "mode": "valor", "value": -500, "durationMs": 100 }""")))).Success);
        Assert.True(Load(SkillJson(null, ("effects", Effects("""{ "type": "debuff", "stat": "maxHp", "mode": "porcentagem", "value": -100, "durationMs": 100 }""")))).Success);
    }

    [Fact]
    public void HealWithoutAnyAmount_IsRefused()
    {
        Assert.Equal(
            "skills.json: golpe: effects[0]: power + attackPercent precisa ser pelo menos 1, veio 0",
            EffectError(Effects("""{ "type": "cura", "power": 0, "attackPercent": 0 }"""), target: "aliado"));
    }

    [Theory]
    [InlineData("aliado", DamageEffect, "dano")]
    [InlineData("proprio", DebuffEffect, "debuff")]
    [InlineData("inimigo", HealEffect, "cura")]
    [InlineData("inimigo", BuffEffect, "buff")]
    public void EffectNotFittingTheTarget_IsRefused(string target, string effect, string type)
    {
        Assert.Equal(
            $"skills.json: golpe: effects[0].type: efeito '{type}' não serve para o alvo {target}",
            EffectError(Effects(effect), target));
    }

    [Fact]
    public void ManyEffectProblems_AreReportedInOneLoad()
    {
        var result = Load(SkillJson(null, ("effects", Effects(
            DamageEffect,
            """{ "type": "debuff", "stat": "sorte", "mode": "valor", "value": 0, "durationMs": 500 }""",
            HealEffect))));

        Assert.Equal(
            [
                "skills.json: golpe: effects[1].stat: valor 'sorte' não é maxHp, maxMp, physicalAttack, magicAttack, physicalDefense, magicDefense, attackIntervalMs, attackRangeTiles, hpRegenTenths, mpRegenTenths nem stepDurationMs",
                "skills.json: golpe: effects[1].value: 0 não muda o atributo",
                "skills.json: golpe: effects[2].type: efeito 'cura' não serve para o alvo inimigo",
            ],
            Messages(result));
    }
}
