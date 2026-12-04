using System.Text.Json.Nodes;
using Valdren.Shared.Appearance;
using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Tests;

/// <summary>
/// Aparência dos NPCs (campo <c>appearance</c> de <c>data/npcs.json</c>):
/// leitura e recusas do carregador, montagem do boneco, busca pelo nome e
/// conferência dos dados reais.
/// </summary>
public class NpcAppearanceTests
{
    private const string Bram = "mestre-bram";

    private const string Placeholder = "__APPEARANCE__";

    /// <summary>
    /// Os arquivos reais com a <c>appearance</c> do NPC trocada pelo JSON cru
    /// dado (<c>null</c> tira o campo). O texto entra cru, sem passar pelo
    /// <see cref="JsonNode"/>, para aceitar chave repetida.
    /// </summary>
    private static GameDataLoadResult LoadWith(string npcId, string? appearanceJson)
    {
        var files = TestGameData.RealFiles();
        var root = JsonNode.Parse(files["npcs.json"])!.AsObject();
        var npc = root["npcs"]!.AsArray().Single(n => (string?)n!["id"] == npcId)!.AsObject();
        npc.Remove("appearance");
        if (appearanceJson is not null)
        {
            npc["appearance"] = Placeholder;
        }

        files["npcs.json"] = root.ToJsonString().Replace($"\"{Placeholder}\"", appearanceJson, StringComparison.Ordinal);
        return GameDataLoader.Load(files);
    }

    private static string Look(string pieces = "[]", string extra = "") =>
        $$"""{ "gender": "masculino", "skinTone": "pele-escura", "hairstyle": "penteado-raspado", "hairColor": "cabelo-preto", "pieces": {{pieces}}{{extra}} }""";

    private static string[] Messages(GameDataLoadResult result) => result.Errors.Select(e => e.ToString()).ToArray();

    private static string SingleError(GameDataLoadResult result)
    {
        Assert.False(result.Success);
        return Assert.Single(Messages(result));
    }

    // Leitura

    [Fact]
    public void Appearance_IsRead_WithLookAndPiecesInFileOrder()
    {
        var result = LoadWith(
            Bram,
            Look("""[ { "piece": "weapon/sword/arming", "modulate": "#d0d8e8" }, { "piece": "torso/armour/plate/male" } ]"""));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data.TryGetNpc(Bram, out var npc));
        var appearance = Assert.IsType<NpcAppearance>(npc.Appearance);
        Assert.Equal(new CharacterLook("masculino", "pele-escura", "penteado-raspado", "cabelo-preto"), appearance.Look);
        Assert.Equal(
            [new NpcAppearancePiece("weapon/sword/arming", "#d0d8e8"), new NpcAppearancePiece("torso/armour/plate/male", null)],
            appearance.Pieces);
    }

    [Fact]
    public void Appearance_WithoutPieces_HasAnEmptyList()
    {
        var result = LoadWith(
            Bram,
            """{ "gender": "masculino", "skinTone": "pele-escura", "hairstyle": "penteado-raspado", "hairColor": "cabelo-preto" }""");

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data.TryGetNpc(Bram, out var npc));
        Assert.Empty(npc.Appearance!.Pieces);
    }

    [Fact]
    public void Npc_WithoutAppearance_HasNull()
    {
        var result = LoadWith(Bram, null);

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
        Assert.True(result.Data.TryGetNpc(Bram, out var npc));
        Assert.Null(npc.Appearance);
    }

    [Fact]
    public void FemaleVariantPiece_IsAccepted()
    {
        var result = LoadWith(Bram, Look("""[ { "piece": "torso/armour/plate/female" } ]"""));

        Assert.True(result.Success, string.Join(Environment.NewLine, Messages(result)));
    }

    // Recusas

    [Fact]
    public void Appearance_OnNoticeBoard_IsRejected()
    {
        var result = LoadWith("quadro-de-avisos-tharn", Look());

        Assert.Equal("npcs.json: quadro-de-avisos-tharn: appearance: quadro não tem aparência", SingleError(result));
    }

    [Fact]
    public void UnknownKey_IsRejected()
    {
        var result = LoadWith(Bram, Look(extra: ", \"eyes\": \"azul\""));

        Assert.Equal("npcs.json: mestre-bram: appearance.eyes: campo desconhecido", SingleError(result));
    }

    [Fact]
    public void RepeatedKey_IsRejected()
    {
        var result = LoadWith(Bram, Look(extra: ", \"gender\": \"masculino\""));

        Assert.Equal("npcs.json: mestre-bram: appearance.gender: campo repetido", SingleError(result));
    }

    [Theory]
    [InlineData("gender")]
    [InlineData("skinTone")]
    [InlineData("hairstyle")]
    [InlineData("hairColor")]
    public void MissingLookKey_IsRejected(string key)
    {
        var node = JsonNode.Parse(Look())!.AsObject();
        node.Remove(key);

        var result = LoadWith(Bram, node.ToJsonString());

        Assert.Equal($"npcs.json: mestre-bram: appearance.{key}: campo obrigatório ausente", SingleError(result));
    }

    [Fact]
    public void LookValue_ThatIsNotText_IsRejected()
    {
        var node = JsonNode.Parse(Look())!.AsObject();
        node["hairColor"] = 3;

        var result = LoadWith(Bram, node.ToJsonString());

        Assert.Equal("npcs.json: mestre-bram: appearance.hairColor: esperado texto, veio número", SingleError(result));
    }

    [Theory]
    [InlineData("gender", "pele-clara", "genero")]
    [InlineData("skinTone", "masculino", "pele")]
    [InlineData("hairstyle", "penteado-inexistente", "penteado")]
    [InlineData("hairColor", "Cabelo-preto", "cor-do-cabelo")]
    public void LookId_OutsideTheRightOption_IsRejected(string key, string value, string option)
    {
        var node = JsonNode.Parse(Look())!.AsObject();
        node[key] = value;

        var result = LoadWith(Bram, node.ToJsonString());

        Assert.Equal(
            $"npcs.json: mestre-bram: appearance.{key}: id '{value}' não existe em appearance.json como {option}",
            SingleError(result));
    }

    [Fact]
    public void Appearance_WithoutAppearanceCollection_IsRejected()
    {
        var files = TestGameData.RealFiles();
        var specs = GameDataLoader.DefaultSpecs.Where(s => s != GameDataLoader.AppearanceSpec).ToArray();

        var result = GameDataLoader.Load(files, specs);

        Assert.False(result.Success);
        Assert.Contains(
            "npcs.json: mestre-bram: appearance: appearance.json não foi carregado; sem ele a aparência não pode ser conferida",
            Messages(result));
    }

    [Fact]
    public void Pieces_ThatIsNotAList_IsRejected()
    {
        var result = LoadWith(Bram, Look("{}"));

        Assert.Equal("npcs.json: mestre-bram: appearance.pieces: esperado lista de objetos, veio objeto", SingleError(result));
    }

    [Fact]
    public void PieceEntry_ThatIsNotAnObject_IsRejected()
    {
        var result = LoadWith(Bram, Look("""[ "weapon/sword/arming" ]"""));

        Assert.Equal("npcs.json: mestre-bram: appearance.pieces[0]: esperado objeto, veio texto", SingleError(result));
    }

    [Fact]
    public void Piece_OutsideTheCatalog_IsRejected()
    {
        var result = LoadWith(Bram, Look("""[ { "piece": "torso/armour/leather/male" }, { "piece": "weapon/hammer/x" } ]"""));

        Assert.Equal(
            "npcs.json: mestre-bram: appearance.pieces[1].piece: peça 'weapon/hammer/x' não existe no catálogo",
            SingleError(result));
    }

    [Fact]
    public void PieceEntry_WithoutPiece_IsRejected()
    {
        var result = LoadWith(Bram, Look("""[ { "modulate": "#ffffff" } ]"""));

        Assert.Equal("npcs.json: mestre-bram: appearance.pieces[0].piece: campo obrigatório ausente", SingleError(result));
    }

    [Fact]
    public void PieceEntry_WithUnknownKey_IsRejected()
    {
        var result = LoadWith(Bram, Look("""[ { "piece": "cape/solid", "cor": "#ffffff" } ]"""));

        Assert.Equal("npcs.json: mestre-bram: appearance.pieces[0].cor: campo desconhecido", SingleError(result));
    }

    [Theory]
    [InlineData("aparencia/corpo/male/light", "peça de corpo não entra em pieces; use gender e skinTone")]
    [InlineData("aparencia/cabeca/male/light", "peça de cabeça não entra em pieces; use gender e skinTone")]
    [InlineData("aparencia/cabelo/plain/black", "peça de cabelo não entra em pieces; use hairstyle e hairColor")]
    public void BasePiece_IsRejected(string piece, string message)
    {
        var result = LoadWith(Bram, Look($$"""[ { "piece": "{{piece}}" } ]"""));

        Assert.Equal($"npcs.json: mestre-bram: appearance.pieces[0].piece: {message}", SingleError(result));
    }

    [Fact]
    public void TwoPiecesOfTheSameKind_AreRejected()
    {
        var result = LoadWith(
            Bram, Look("""[ { "piece": "torso/chainmail/male" }, { "piece": "cape/solid" }, { "piece": "torso/armour/plate/male" } ]"""));

        Assert.Equal("npcs.json: mestre-bram: appearance.pieces[2].piece: já há peça de torso", SingleError(result));
    }

    [Theory]
    [InlineData("\"9098a0\"", "'9098a0'")]
    [InlineData("\"#9098a\"", "'#9098a'")]
    [InlineData("12", "número")]
    public void Modulate_OutsideRrggbb_IsRejected(string modulate, string came)
    {
        var result = LoadWith(Bram, Look($$"""[ { "piece": "cape/solid", "modulate": {{modulate}} } ]"""));

        Assert.Equal(
            $"npcs.json: mestre-bram: appearance.pieces[0].modulate: esperado cor #RRGGBB, veio {came}",
            SingleError(result));
    }

    // Montagem

    private static NpcAppearance Appearance(string gender, params (string Piece, string? Modulate)[] pieces) =>
        new(
            new CharacterLook(gender, "pele-oliva", "penteado-longo", "cabelo-ruivo"),
            [.. pieces.Select(p => new NpcAppearancePiece(p.Piece, p.Modulate))]);

    [Fact]
    public void Compose_BuildsBaseFromTheLook_AndPiecesInSlotOrder()
    {
        // Ordem do arquivo embaralhada: capa, bota, arma, torso, escudo.
        var appearance = Appearance(
            "masculino",
            ("cape/solid", "#7a2a2a"),
            ("feet/boots/basic/male", null),
            ("weapon/sword/arming", null),
            ("torso/chainmail/male", "#9098a0"),
            ("shield/crusader", null));

        var composition = CharacterLayers.ComposeNpc(appearance, TestGameData.Real);

        Assert.Equal(
            [
                "aparencia/corpo/male/olive",
                "aparencia/cabeca/male/olive",
                "aparencia/cabelo/long_straight/redhead",
                "weapon/sword/arming",
                "shield/crusader",
                "torso/chainmail/male",
                "feet/boots/basic/male",
                "cape/solid",
            ],
            composition.Layers.Select(l => l.PieceId).Distinct());
        Assert.Equal("weapon/sword/arming", composition.Weapon?.Id);
        Assert.Equal("#9098a0", composition.Layers.First(l => l.PieceId == "torso/chainmail/male").Modulate);
        Assert.All(composition.Layers.Where(l => l.PieceId.StartsWith("aparencia/", StringComparison.Ordinal)), l => Assert.Null(l.Modulate));
    }

    [Fact]
    public void Compose_MatchesThePlayerComposition_ForTheSameLook()
    {
        var look = new CharacterLook("masculino", "pele-oliva", "penteado-longo", "cabelo-ruivo");
        var npc = CharacterLayers.ComposeNpc(new NpcAppearance(look, []), TestGameData.Real);
        var player = CharacterLayers.Compose(null, look, TestGameData.Real);

        Assert.Equal(player.Layers.Select(l => (l.PieceId, l.Slot)), npc.Layers.Select(l => (l.PieceId, l.Slot)));
        Assert.Equal(player.Look, npc.Look);
    }

    [Fact]
    public void Compose_UsesTheFemaleVariant_OnTheFemaleBody()
    {
        var appearance = Appearance(
            "feminino", ("torso/chainmail/male", null), ("legs/pantaloons/male", null), ("cape/solid", null));

        var ids = CharacterLayers.ComposeNpc(appearance, TestGameData.Real).Layers.Select(l => l.PieceId).Distinct().ToArray();

        Assert.Contains("aparencia/corpo/female/olive", ids);
        Assert.Contains("torso/chainmail/female", ids);
        Assert.Contains("legs/pantaloons/thin", ids);
        Assert.Contains("cape/solid", ids);
        Assert.DoesNotContain("torso/chainmail/male", ids);
    }

    [Fact]
    public void Compose_HelmetHidesTheHair()
    {
        var appearance = Appearance("masculino", ("hat/helmet/kettle/adult", null));

        var composition = CharacterLayers.ComposeNpc(appearance, TestGameData.Real);

        Assert.DoesNotContain(composition.Layers, l => l.Slot == LayerSlot.Hair);
        Assert.Contains(composition.Layers, l => l.Slot == LayerSlot.Helmet);
    }

    [Fact]
    public void Compose_IgnoresUnknownBaseAndRepeatedPieces_WithoutThrowing()
    {
        var appearance = Appearance(
            "masculino",
            ("nao/existe", null),
            ("aparencia/corpo/female/brown", null),
            ("torso/chainmail/male", "#111111"),
            ("torso/armour/plate/male", "#222222"));

        var composition = CharacterLayers.ComposeNpc(appearance, TestGameData.Real);

        Assert.Equal(
            ["aparencia/corpo/male/olive", "aparencia/cabeca/male/olive", "aparencia/cabelo/long_straight/redhead", "torso/chainmail/male"],
            composition.Layers.Select(l => l.PieceId).Distinct());
        Assert.Null(composition.Weapon);
    }

    [Fact]
    public void Compose_WithInvalidLook_UsesTheDefaults()
    {
        var appearance = new NpcAppearance(new CharacterLook("x", "y", "z", "w"), []);

        var composition = CharacterLayers.ComposeNpc(appearance, TestGameData.Real);

        Assert.Equal(CharacterLookDefaults.Look, composition.Look);
    }

    // Busca pelo nome

    [Fact]
    public void TryGetNpcByName_FindsTheExactName()
    {
        Assert.True(TestGameData.Real.TryGetNpcByName("Bram, mestre de armas", out var npc));
        Assert.Equal(Bram, npc.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("bram, mestre de armas")]
    [InlineData("Ninguém")]
    public void TryGetNpcByName_ReturnsFalse_ForUnknownOrNull(string? name)
    {
        Assert.False(TestGameData.Real.TryGetNpcByName(name, out var npc));
        Assert.Null(npc);
    }

    [Fact]
    public void TryGetNpcByName_WithRepeatedNames_ReturnsTheFirst()
    {
        var data = new GameData(
            [],
            [],
            npcs: [new NpcData("a", "Igual", "d"), new NpcData("b", "Igual", "d")]);

        Assert.True(data.TryGetNpcByName("Igual", out var npc));
        Assert.Equal("a", npc.Id);
    }

    // Dados reais

    [Fact]
    public void RealData_EveryPersonHasAppearance_AndTheBoardHasNone()
    {
        foreach (var npc in TestGameData.Real.Npcs)
        {
            if (npc.Kind == NpcKind.NoticeBoard)
            {
                Assert.Null(npc.Appearance);
            }
            else
            {
                Assert.NotNull(npc.Appearance);
            }
        }

        Assert.Equal(8, TestGameData.Real.Npcs.Count(n => n.Appearance is not null));
    }

    [Fact]
    public void RealData_EveryPieceIsInTheCatalog_AndEveryLookIdInTheRightOption()
    {
        var data = TestGameData.Real;
        foreach (var npc in data.Npcs)
        {
            if (npc.Appearance is not { } appearance)
            {
                continue;
            }

            foreach (var option in CharacterLooks.Options)
            {
                Assert.True(
                    data.IsAppearance(CharacterLooks.IdOf(appearance.Look, option), option),
                    $"{npc.Id}: {option}");
            }

            foreach (var piece in appearance.Pieces)
            {
                Assert.True(LpcPieces.TryGet(piece.PieceId, out var found), $"{npc.Id}: {piece.PieceId}");
                Assert.DoesNotContain(found.Kind, new[] { LpcPieceKind.Body, LpcPieceKind.Head, LpcPieceKind.Hair });
            }
        }
    }
}
