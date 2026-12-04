using System.Text.Json.Nodes;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;

namespace Valdren.Tests;

/// <summary>
/// Aparência dos monstros (campo <c>appearance</c> de <c>data/monsters.json</c>,
/// #271): leitura das duas formas, recusas do carregador e conferência dos
/// dados reais.
/// </summary>
public class MonsterAppearanceTests
{
    private const string Raider = "saqueador";

    private const string Placeholder = "__APPEARANCE__";

    /// <summary>
    /// Os arquivos reais com a <c>appearance</c> do monstro trocada pelo JSON
    /// cru dado (<c>null</c> tira o campo). O texto entra cru, sem passar pelo
    /// <see cref="JsonNode"/>, para aceitar chave repetida.
    /// </summary>
    private static GameDataLoadResult LoadWith(string monsterId, string? appearanceJson)
    {
        var files = TestGameData.RealFiles();
        var root = JsonNode.Parse(files["monsters.json"])!.AsObject();
        var monster = root["monsters"]!.AsArray().Single(m => (string?)m!["id"] == monsterId)!.AsObject();
        monster.Remove("appearance");
        if (appearanceJson is not null)
        {
            monster["appearance"] = Placeholder;
        }

        files["monsters.json"] = root.ToJsonString().Replace($"\"{Placeholder}\"", appearanceJson, StringComparison.Ordinal);
        return GameDataLoader.Load(files);
    }

    private static string Layered(string pieces = "[]", string attack = "\"slash\"", string extra = "") =>
        $$"""{ "body": "body/bodies/skeleton", "head": "head/heads/skeleton/adult", "pieces": {{pieces}}, "attack": {{attack}}{{extra}} }""";

    private static string[] Messages(GameDataLoadResult result) => result.Errors.Select(e => e.ToString()).ToArray();

    private static string SingleError(GameDataLoadResult result)
    {
        Assert.False(result.Success);
        return Assert.Single(Messages(result));
    }

    private static MonsterData Monster(GameDataLoadResult result, string id)
    {
        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data.TryGetMonster(id, out var monster));
        return monster;
    }

    // Leitura

    [Fact]
    public void LayeredAppearance_IsRead_WithPiecesInFileOrder()
    {
        var result = LoadWith(
            Raider,
            Layered(
                """[ { "piece": "torso/clothes/longsleeve/longsleeve/male", "modulate": "#6a5a3a" }, { "piece": "torso/armour/leather/male" } ]""",
                "\"thrust\""));

        var appearance = Assert.IsType<MonsterAppearance>(Monster(result, Raider).Appearance);
        Assert.True(appearance.IsLayered);
        Assert.False(appearance.IsCreature);
        Assert.Equal("body/bodies/skeleton", appearance.Body);
        Assert.Equal("head/heads/skeleton/adult", appearance.Head);
        Assert.Equal(
            [
                new NpcAppearancePiece("torso/clothes/longsleeve/longsleeve/male", "#6a5a3a"),
                new NpcAppearancePiece("torso/armour/leather/male", null),
            ],
            appearance.Pieces);
        Assert.Equal(CharacterAnimation.Thrust, appearance.Attack);
        Assert.Null(appearance.Creature);
    }

    [Fact]
    public void LayeredAppearance_WithoutPieces_HasAnEmptyList()
    {
        var result = LoadWith(
            Raider, """{ "body": "body/bodies/zombie", "head": "head/heads/zombie/adult", "attack": "spellcast" }""");

        var appearance = Monster(result, Raider).Appearance!;
        Assert.Empty(appearance.Pieces);
        Assert.Equal(CharacterAnimation.Spellcast, appearance.Attack);
    }

    [Fact]
    public void CreatureAppearance_IsRead_WithModulateAndGrayscale()
    {
        var result = LoadWith(Raider, """{ "creature": "lobo-3", "modulate": "#a0a0a0", "grayscale": true }""");

        var appearance = Monster(result, Raider).Appearance!;
        Assert.True(appearance.IsCreature);
        Assert.False(appearance.IsLayered);
        Assert.Equal("lobo-3", appearance.Creature);
        Assert.Equal("#a0a0a0", appearance.Modulate);
        Assert.True(appearance.Grayscale);
        Assert.Null(appearance.Attack);
        Assert.Empty(appearance.Pieces);
    }

    [Fact]
    public void CreatureAppearance_WithoutOptionals_HasNoColorAndNoGrayscale()
    {
        var result = LoadWith(Raider, """{ "creature": "golem" }""");

        var appearance = Monster(result, Raider).Appearance!;
        Assert.Null(appearance.Modulate);
        Assert.False(appearance.Grayscale);
    }

    [Fact]
    public void Monster_WithoutAppearance_IsValidAndHasNull()
    {
        var result = LoadWith(Raider, null);

        Assert.Null(Monster(result, Raider).Appearance);
    }

    [Fact]
    public void RepeatedPieceKinds_AreAccepted()
    {
        var result = LoadWith(
            Raider,
            Layered("""[ { "piece": "torso/clothes/longsleeve/longsleeve/male" }, { "piece": "torso/armour/leather/male" }, { "piece": "torso/chainmail/male" } ]"""));

        Assert.Equal(3, Monster(result, Raider).Appearance!.Pieces.Count);
    }

    // Recusas

    [Fact]
    public void BothForms_AreRejected()
    {
        var result = LoadWith(Raider, Layered(extra: ", \"creature\": \"coelho\""));

        Assert.Equal(
            "monsters.json: saqueador: appearance: use body e head ou creature, não as duas formas",
            SingleError(result));
    }

    [Fact]
    public void NeitherForm_IsRejected()
    {
        var result = LoadWith(Raider, """{ "attack": "slash" }""");

        Assert.Equal(
            "monsters.json: saqueador: appearance: falta a forma: body e head, ou creature", SingleError(result));
    }

    [Fact]
    public void EmptyObject_IsRejected()
    {
        var result = LoadWith(Raider, "{ }");

        Assert.Equal(
            "monsters.json: saqueador: appearance: falta a forma: body e head, ou creature", SingleError(result));
    }

    [Fact]
    public void BodyThatIsNotABody_IsRejected()
    {
        var result = LoadWith(
            Raider, """{ "body": "head/heads/skeleton/adult", "head": "head/heads/skeleton/adult", "attack": "slash" }""");

        Assert.Equal(
            "monsters.json: saqueador: appearance.body: peça 'head/heads/skeleton/adult' é de cabeça, esperado corpo",
            SingleError(result));
    }

    [Fact]
    public void HeadThatIsNotAHead_IsRejected()
    {
        var result = LoadWith(
            Raider, """{ "body": "body/bodies/skeleton", "head": "body/bodies/zombie", "attack": "slash" }""");

        Assert.Equal(
            "monsters.json: saqueador: appearance.head: peça 'body/bodies/zombie' é de corpo, esperado cabeça",
            SingleError(result));
    }

    [Fact]
    public void UnknownBody_IsRejected()
    {
        var result = LoadWith(
            Raider, """{ "body": "body/bodies/troll", "head": "head/heads/skeleton/adult", "attack": "slash" }""");

        Assert.Equal(
            "monsters.json: saqueador: appearance.body: peça 'body/bodies/troll' não existe no catálogo",
            SingleError(result));
    }

    [Fact]
    public void MissingHead_IsRejected()
    {
        var result = LoadWith(Raider, """{ "body": "body/bodies/skeleton", "attack": "slash" }""");

        Assert.Equal("monsters.json: saqueador: appearance.head: campo obrigatório ausente", SingleError(result));
    }

    [Fact]
    public void HairPiece_IsRejected()
    {
        var result = LoadWith(Raider, Layered("""[ { "piece": "aparencia/cabelo/plain/black" } ]"""));

        Assert.Equal(
            "monsters.json: saqueador: appearance.pieces[0].piece: peça de cabelo não entra em pieces; o monstro não tem cabelo",
            SingleError(result));
    }

    [Fact]
    public void BodyPieceInPieces_IsRejected()
    {
        var result = LoadWith(Raider, Layered("""[ { "piece": "body/bodies/zombie" } ]"""));

        Assert.Equal(
            "monsters.json: saqueador: appearance.pieces[0].piece: peça de corpo não entra em pieces; use body",
            SingleError(result));
    }

    [Fact]
    public void UnknownPiece_IsRejected()
    {
        var result = LoadWith(Raider, Layered("""[ { "piece": "torso/robe/purple" } ]"""));

        Assert.Equal(
            "monsters.json: saqueador: appearance.pieces[0].piece: peça 'torso/robe/purple' não existe no catálogo",
            SingleError(result));
    }

    [Fact]
    public void PieceWithBadModulate_IsRejected()
    {
        var result = LoadWith(Raider, Layered("""[ { "piece": "torso/chainmail/male", "modulate": "vermelho" } ]"""));

        Assert.Equal(
            "monsters.json: saqueador: appearance.pieces[0].modulate: esperado cor #RRGGBB, veio 'vermelho'",
            SingleError(result));
    }

    [Fact]
    public void InvalidAttack_IsRejected()
    {
        var result = LoadWith(Raider, Layered(attack: "\"bite\""));

        Assert.Equal(
            "monsters.json: saqueador: appearance.attack: valor 'bite' não é slash, thrust, shoot nem spellcast",
            SingleError(result));
    }

    [Fact]
    public void MissingAttack_IsRejected()
    {
        var result = LoadWith(Raider, """{ "body": "body/bodies/skeleton", "head": "head/heads/skeleton/adult" }""");

        Assert.Equal("monsters.json: saqueador: appearance.attack: campo obrigatório ausente", SingleError(result));
    }

    [Fact]
    public void AttackOnCreature_IsRejected()
    {
        var result = LoadWith(Raider, """{ "creature": "coelho", "attack": "slash" }""");

        Assert.Equal(
            "monsters.json: saqueador: appearance.attack: só na forma em camadas (body e head)", SingleError(result));
    }

    [Fact]
    public void GrayscaleOnLayered_IsRejected()
    {
        var result = LoadWith(Raider, Layered(extra: ", \"grayscale\": true"));

        Assert.Equal(
            "monsters.json: saqueador: appearance.grayscale: só na forma de criatura (creature)", SingleError(result));
    }

    [Fact]
    public void UnknownCreature_IsRejected()
    {
        var result = LoadWith(Raider, """{ "creature": "dragao" }""");

        Assert.Equal(
            "monsters.json: saqueador: appearance.creature: criatura 'dragao' não existe no catálogo", SingleError(result));
    }

    [Theory]
    [InlineData("\"#12345\"", "'#12345'")]
    [InlineData("\"cinza\"", "'cinza'")]
    [InlineData("3", "número")]
    public void CreatureModulate_OutOfFormat_IsRejected(string value, string came)
    {
        var result = LoadWith(Raider, $$"""{ "creature": "coelho", "modulate": {{value}} }""");

        Assert.Equal(
            $"monsters.json: saqueador: appearance.modulate: esperado cor #RRGGBB, veio {came}", SingleError(result));
    }

    [Fact]
    public void GrayscaleThatIsNotBoolean_IsRejected()
    {
        var result = LoadWith(Raider, """{ "creature": "coelho", "grayscale": "sim" }""");

        Assert.Equal(
            "monsters.json: saqueador: appearance.grayscale: esperado booleano (true ou false), veio texto",
            SingleError(result));
    }

    [Fact]
    public void UnknownField_IsRejected()
    {
        var result = LoadWith(Raider, """{ "creature": "coelho", "scale": 2 }""");

        Assert.Equal("monsters.json: saqueador: appearance.scale: campo desconhecido", SingleError(result));
    }

    [Fact]
    public void RepeatedField_IsRejected()
    {
        var result = LoadWith(Raider, """{ "creature": "coelho", "creature": "javali" }""");

        Assert.Equal("monsters.json: saqueador: appearance.creature: campo repetido", SingleError(result));
    }

    [Fact]
    public void AppearanceThatIsNotAnObject_IsRejected()
    {
        var result = LoadWith(Raider, "\"coelho\"");

        Assert.Equal("monsters.json: saqueador: appearance: esperado objeto, veio texto", SingleError(result));
    }

    // Conteúdo real

    [Fact]
    public void RealMonsters_AllHaveAnAppearance_FourCreaturesAndTenLayered()
    {
        var monsters = TestGameData.Real.Monsters;
        Assert.Equal(14, monsters.Count);
        Assert.All(monsters, m => Assert.NotNull(m.Appearance));
        Assert.Equal(
            ["coelho-de-chifre", "guardiao-de-pedra", "javali-do-campo", "lobo-das-colinas"],
            monsters.Where(m => m.Appearance!.IsCreature).Select(m => m.Id).Order(StringComparer.Ordinal));
        Assert.Equal(10, monsters.Count(m => m.Appearance!.IsLayered));
    }

    [Fact]
    public void RealMonsters_NeverFallBackToTheCircle()
    {
        Assert.All(TestGameData.Real.Monsters, m =>
            Assert.NotEqual(MonsterVisualKind.Circle, MonsterVisuals.Resolve(m).Kind));
    }

    [Fact]
    public void RealWolf_IsTheFirstSheetInGrayscale()
    {
        Assert.True(TestGameData.Real.TryGetMonster("lobo-das-colinas", out var wolf));
        Assert.Equal("lobo-1", wolf.Appearance!.Creature);
        Assert.True(wolf.Appearance.Grayscale);
    }

    [Fact]
    public void RealLayeredMonsters_HaveTheAttackSheetInTheBodyAndInTheWeapon()
    {
        foreach (var monster in TestGameData.Real.Monsters.Where(m => m.Appearance!.IsLayered))
        {
            var visual = MonsterVisuals.Resolve(monster);
            var composition = Assert.IsType<CharacterComposition>(visual.Composition);
            var sheet = CharacterAnimations.SheetFor(MonsterVisuals.AttackAnimation(monster));
            Assert.True(
                composition.Layers.Any(l => l.Slot == LayerSlot.Body && l.Layer.SheetFor(sheet) is not null),
                $"{monster.Id}: corpo sem {sheet}");
            if (composition.Weapon is { } weapon)
            {
                Assert.True(weapon.Layers.Any(l => l.SheetFor(sheet) is not null), $"{monster.Id}: {weapon.Id} sem {sheet}");
            }
        }
    }
}
