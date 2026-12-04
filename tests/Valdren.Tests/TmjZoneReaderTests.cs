using Valdren.Shared.World;

namespace Valdren.Tests;

public class TmjZoneReaderTests
{
    private const string Source = "teste-em-texto.tmj";

    private static string ZonePath(string fileName) =>
        Path.Combine(AppContext.BaseDirectory, "Zones", fileName);

    private const string ValidExit = """
        {
          "id": 1, "name": "saida", "x": 0, "y": 32, "width": 32, "height": 32, "rotation": 0,
          "properties": [
            { "name": "destino_zona", "type": "string", "value": "teste_a" },
            { "name": "destino_x", "type": "int", "value": 1 },
            { "name": "destino_y", "type": "int", "value": 2 }
          ]
        }
        """;

    private const string ValidPoint = """
        {
          "id": 2, "name": "entrada", "point": true, "x": 16, "y": 16,
          "properties": [ { "name": "tipo", "type": "string", "value": "entrada" } ]
        }
        """;

    /// <summary>Monta um mapa 2×2 válido em texto, com partes trocáveis.</summary>
    private static string Map(
        string orientation = "\"orthogonal\"",
        string infinite = "false",
        string tileWidth = "32",
        string tileHeight = "32",
        string exits = ValidExit,
        string points = ValidPoint,
        string collision = "[0, 1, 0, 0]",
        string extraLayers = "",
        string extraFields = "",
        string decoration = "[0, 0, 0, 0]")
    {
        return $$"""
            {
              {{extraFields}}
              "orientation": {{orientation}},
              "infinite": {{infinite}},
              "tilewidth": {{tileWidth}},
              "tileheight": {{tileHeight}},
              "width": 2,
              "height": 2,
              "layers": [
                { "name": "chao", "type": "tilelayer", "width": 2, "height": 2, "data": [1, 1, 1, 1] },
                { "name": "decoracao", "type": "tilelayer", "width": 2, "height": 2, "data": {{decoration}} },
                { "name": "colisao", "type": "tilelayer", "width": 2, "height": 2, "data": {{collision}} },
                { "name": "saidas", "type": "objectgroup", "objects": [ {{exits}} ] },
                { "name": "pontos", "type": "objectgroup", "objects": [ {{points}} ] }
                {{extraLayers}}
              ]
            }
            """;
    }

    private static ZoneFormatException Rejects(string json)
    {
        var ex = Assert.Throws<ZoneFormatException>(() => TmjZoneReader.Read(json, Source));
        Assert.Equal(Source, ex.SourceName);
        Assert.Contains(Source, ex.Message);
        return ex;
    }

    private static ZoneFormatException RejectsFile(string fileName)
    {
        var path = ZonePath(fileName);
        var ex = Assert.Throws<ZoneFormatException>(() => TmjZoneReader.ReadFile(path));
        Assert.Equal(path, ex.SourceName);
        Assert.Contains(path, ex.Message);
        return ex;
    }

    [Fact]
    public void ReadFile_ValidMap_ReadsDimensions()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("valida.tmj"));

        Assert.Equal(6, map.Grid.Width);
        Assert.Equal(5, map.Grid.Height);
    }

    [Fact]
    public void ReadFile_ValidMap_NonZeroCollisionTilesBlock()
    {
        var grid = TmjZoneReader.ReadFile(ZonePath("valida.tmj")).Grid;

        var blocked = new HashSet<(int, int)> { (0, 0), (5, 0), (2, 2), (3, 2), (0, 4) };
        for (var y = 0; y < 5; y++)
        {
            for (var x = 0; x < 6; x++)
            {
                Assert.True(blocked.Contains((x, y)) == grid.IsBlocked(x, y), $"Tile ({x}, {y}) com bloqueio errado.");
            }
        }
    }

    [Fact]
    public void ReadFile_ValidMap_ReadsExitInTiles()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("valida.tmj"));

        var exit = Assert.Single(map.Exits);
        Assert.Equal(new ZoneExit(5, 1, 1, 2, "teste_a", 3, 4), exit);
    }

    [Fact]
    public void ReadFile_ValidMap_ReadsPointsWithTypePositionAndId()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("valida.tmj"));

        Assert.Equal(
            new[]
            {
                new ZonePoint(1, 1, ZonePointType.Entry, null),
                new ZonePoint(2, 3, ZonePointType.Respawn, null),
                new ZonePoint(4, 2, ZonePointType.Monster, "monstro_teste"),
                new ZonePoint(0, 4, ZonePointType.Npc, "npc_teste"),
            },
            map.Points);
    }

    [Fact]
    public void ReadFile_ValidMap_ReadsDrawableLayers()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("valida.tmj"));

        Assert.Equal((6, 5), (map.Ground.Width, map.Ground.Height));
        Assert.Equal((6, 5), (map.Decoration.Width, map.Decoration.Height));
        for (var y = 0; y < 5; y++)
        {
            for (var x = 0; x < 6; x++)
            {
                Assert.Equal(1u, map.Ground.GetGid(x, y));
                var decorated = (x, y) is (1, 1) or (4, 3);
                Assert.Equal(decorated ? 2u : 0u, map.Decoration.GetGid(x, y));
            }
        }
    }

    [Fact]
    public void ReadFile_ValidMapWithEmptyTilesets_IsAccepted()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("valida.tmj"));

        Assert.Empty(map.Tilesets);
    }

    [Fact]
    public void Read_WithoutTilesetsField_HasEmptyList()
    {
        Assert.Empty(TmjZoneReader.Read(Map(), Source).Tilesets);
    }

    [Fact]
    public void Read_ExternalTilesets_AreReadInFileOrder()
    {
        var json = Map(extraFields: """
            "tilesets": [
              { "firstgid": 1, "source": "../tilesets/provisorio.tsj" },
              { "firstgid": 6, "source": "../tilesets/outro.tsj" }
            ],
            """);

        var map = TmjZoneReader.Read(json, Source);

        Assert.Equal(
            new[] { new ZoneTilesetRef(1, "../tilesets/provisorio.tsj"), new ZoneTilesetRef(6, "../tilesets/outro.tsj") },
            map.Tilesets);
    }

    [Fact]
    public void Read_DrawableLayers_KeepFlipBits()
    {
        var map = TmjZoneReader.Read(Map(decoration: "[2147483650, 0, 0, 3]"), Source);

        Assert.Equal(2147483650u, map.Decoration.GetGid(0, 0));
        Assert.Equal(3u, map.Decoration.GetGid(1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => map.Decoration.GetGid(2, 0));
    }

    [Fact]
    public void Read_EmbeddedTileset_IsRejected()
    {
        var json = Map(extraFields: """
            "tilesets": [ { "firstgid": 1, "name": "embutido", "image": "x.png", "tilewidth": 32, "tileheight": 32 } ],
            """);

        var ex = Rejects(json);

        Assert.Contains("embutido", ex.Message);
        Assert.Contains("tileset externo .tsj", ex.Message);
    }

    [Theory]
    [InlineData("""{ "firstgid": 0, "source": "a.tsj" }""", "'firstgid'")]
    [InlineData("""{ "source": "a.tsj" }""", "'firstgid'")]
    [InlineData("""{ "firstgid": "1", "source": "a.tsj" }""", "'firstgid'")]
    [InlineData("""{ "firstgid": 1, "source": "" }""", "'source'")]
    [InlineData("""{ "firstgid": 1, "source": 5 }""", "'source'")]
    [InlineData("""{ "firstgid": 1, "source": "a.tsj" }, { "firstgid": 1, "source": "b.tsj" }""", "'firstgid' 1")]
    [InlineData("42", "objeto")]
    public void Read_InvalidTilesetEntry_IsRejected(string items, string expected)
    {
        var ex = Rejects(Map(extraFields: $"\"tilesets\": [ {items} ],"));

        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Read_TilesetsNotAList_IsRejected()
    {
        var ex = Rejects(Map(extraFields: "\"tilesets\": {},"));

        Assert.Contains("'tilesets'", ex.Message);
    }

    [Fact]
    public void ReadFile_MissingLayer_IsRejected()
    {
        var ex = RejectsFile("camada-faltando.tmj");

        Assert.Contains("'colisao'", ex.Message);
    }

    [Fact]
    public void ReadFile_ExitWithoutDestination_IsRejected()
    {
        var ex = RejectsFile("saida-sem-destino.tmj");

        Assert.Contains("'destino_zona'", ex.Message);
    }

    [Fact]
    public void ReadFile_CompressedLayer_IsRejected()
    {
        var ex = RejectsFile("comprimido.tmj");

        Assert.Contains("CSV", ex.Message);
        Assert.Contains("'chao'", ex.Message);
    }

    [Fact]
    public void Read_ValidText_IsAccepted()
    {
        var map = TmjZoneReader.Read(Map(), Source);

        Assert.False(map.Grid.IsBlocked(0, 0));
        Assert.True(map.Grid.IsBlocked(1, 0));
        Assert.Equal(new ZoneExit(0, 1, 1, 1, "teste_a", 1, 2), Assert.Single(map.Exits));
        Assert.Equal(new ZonePoint(0, 0, ZonePointType.Entry, null), Assert.Single(map.Points));
    }

    [Fact]
    public void Read_WithoutSafeProperty_IsNotSafe()
    {
        Assert.False(TmjZoneReader.Read(Map(), Source).IsSafe);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void Read_SafeProperty_IsRead(string value, bool expected)
    {
        var properties = $$"""
            "properties": [
              { "name": "provisorio", "type": "bool", "value": true },
              { "name": "segura", "type": "bool", "value": {{value}} }
            ],
            """;

        Assert.Equal(expected, TmjZoneReader.Read(Map(extraFields: properties), Source).IsSafe);
    }

    [Fact]
    public void Read_OnlyUnknownMapProperties_AreIgnored()
    {
        var properties = """ "properties": [ { "name": "provisorio", "type": "bool", "value": true } ], """;

        Assert.False(TmjZoneReader.Read(Map(extraFields: properties), Source).IsSafe);
    }

    [Theory]
    [InlineData("""{ "name": "segura", "type": "string", "value": "true" }""", "do tipo \"string\"")]
    [InlineData("""{ "name": "segura", "value": true }""", "do tipo (sem tipo)")]
    [InlineData("""{ "name": "segura", "type": "bool", "value": "sim" }""", "igual a \"sim\"")]
    [InlineData("""{ "name": "segura", "type": "bool", "value": 1 }""", "igual a 1")]
    [InlineData("""{ "name": "segura", "type": "bool" }""", "igual a (sem valor)")]
    public void Read_SafePropertyWithWrongType_IsRejected(string property, string expected)
    {
        var ex = Rejects(Map(extraFields: $$""" "properties": [ {{property}} ], """));

        Assert.Contains("'segura'", ex.Message);
        Assert.Contains(expected, ex.Message);
        Assert.Contains("o mapa", ex.Message);
    }

    // Bônus de grupo da zona (#239)

    [Fact]
    public void Read_WithoutPartyBonusProperties_HasNoBonus()
    {
        var map = TmjZoneReader.Read(Map(), Source);

        Assert.Equal(default, map.PartyBonus);
        Assert.Equal((0, 0), (map.PartyBonus.ExperiencePercent, map.PartyBonus.LootPercent));
    }

    [Theory]
    [InlineData(30, 50)]
    [InlineData(0, 0)]
    [InlineData(500, 500)]
    public void Read_PartyBonusProperties_AreRead(int experience, int loot)
    {
        var properties = $$"""
            "properties": [
              { "name": "bonus_grupo_loot", "type": "int", "value": {{loot}} },
              { "name": "bonus_grupo_xp", "type": "int", "value": {{experience}} },
              { "name": "provisorio", "type": "bool", "value": true }
            ],
            """;

        Assert.Equal(new ZonePartyBonus(experience, loot), TmjZoneReader.Read(Map(extraFields: properties), Source).PartyBonus);
    }

    [Fact]
    public void Read_OnlyOnePartyBonusProperty_LeavesTheOtherAtZero()
    {
        var properties = """ "properties": [ { "name": "bonus_grupo_xp", "type": "int", "value": 20 } ], """;

        Assert.Equal(new ZonePartyBonus(20, 0), TmjZoneReader.Read(Map(extraFields: properties), Source).PartyBonus);
    }

    [Theory]
    [InlineData("bonus_grupo_xp", "\"string\"", "\"30\"", "do tipo \"string\"")]
    [InlineData("bonus_grupo_loot", "\"float\"", "1.5", "do tipo \"float\"")]
    [InlineData("bonus_grupo_xp", "\"int\"", "-1", "igual a -1")]
    [InlineData("bonus_grupo_loot", "\"int\"", "501", "igual a 501")]
    [InlineData("bonus_grupo_xp", "\"int\"", "\"30\"", "igual a \"30\"")]
    public void Read_PartyBonusOutOfRangeOrWithWrongType_IsRejected(string name, string type, string value, string expected)
    {
        var ex = Rejects(Map(extraFields: $$""" "properties": [ { "name": "{{name}}", "type": {{type}}, "value": {{value}} } ], """));

        Assert.Contains($"'{name}'", ex.Message);
        Assert.Contains(expected, ex.Message);
        Assert.Contains("o mapa", ex.Message);
    }

    [Fact]
    public void Read_MapPropertiesNotAList_IsRejected()
    {
        var ex = Rejects(Map(extraFields: """ "properties": { "segura": true }, """));

        Assert.Contains("'properties'", ex.Message);
    }

    [Fact]
    public void ReadFile_LightsMap_ReadsAmbientAndLightPoints()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("luzes.tmj"));

        // Alfa do Tiled (#AARRGGBB) ignorado.
        Assert.Equal(new ZoneColor(0x30, 0x30, 0x50), map.AmbientLight);
        Assert.Equal(
            new[]
            {
                new ZoneLight(80.5f, 48f, 6, new ZoneColor(0x40, 0xA0, 0xFF)),
                new ZoneLight(112f, 80f, ZoneLights.DefaultRadiusTiles, ZoneLights.DefaultColor),
            },
            map.LightPoints);

        // Os pontos 'luz' não entram em Points.
        Assert.Equal([new ZonePoint(0, 0, ZonePointType.Entry, null)], map.Points);
    }

    [Fact]
    public void Read_WithoutLightProperties_HasNoAmbientNorLights()
    {
        var map = TmjZoneReader.Read(Map(), Source);

        Assert.Null(map.AmbientLight);
        Assert.Empty(map.LightPoints);
    }

    [Theory]
    [InlineData("#203040")]
    [InlineData("#ff203040")]
    [InlineData("#FF203040")]
    public void Read_AmbientLight_IsRead(string value)
    {
        var properties = $$""" "properties": [ { "name": "luz_ambiente", "type": "color", "value": "{{value}}" } ], """;

        Assert.Equal(new ZoneColor(0x20, 0x30, 0x40), TmjZoneReader.Read(Map(extraFields: properties), Source).AmbientLight);
    }

    [Fact]
    public void Read_EmptyAmbientLight_IsDaylight()
    {
        var properties = """ "properties": [ { "name": "luz_ambiente", "type": "color", "value": "" } ], """;

        Assert.Null(TmjZoneReader.Read(Map(extraFields: properties), Source).AmbientLight);
    }

    [Theory]
    [InlineData("""{ "name": "luz_ambiente", "type": "string", "value": "#203040" }""", "do tipo \"string\"")]
    [InlineData("""{ "name": "luz_ambiente", "value": "#203040" }""", "do tipo (sem tipo)")]
    [InlineData("""{ "name": "luz_ambiente", "type": "color", "value": "azul" }""", "'azul'")]
    [InlineData("""{ "name": "luz_ambiente", "type": "color", "value": "#20304" }""", "'#20304'")]
    [InlineData("""{ "name": "luz_ambiente", "type": "color", "value": "#2030zz" }""", "'#2030zz'")]
    [InlineData("""{ "name": "luz_ambiente", "type": "color", "value": 3 }""", "igual a 3")]
    public void Read_AmbientLightWithWrongTypeOrValue_IsRejected(string property, string expected)
    {
        var ex = Rejects(Map(extraFields: $$""" "properties": [ {{property}} ], """));

        Assert.Contains("'luz_ambiente'", ex.Message);
        Assert.Contains("o mapa", ex.Message);
        Assert.Contains(expected, ex.Message);
    }

    /// <summary>Ponto <c>luz</c> 'tocha' em (40, 8) px, sem 'id', com propriedades extras.</summary>
    private static string LightPoint(string extraProperties = "") => $$"""
        { "id": 7, "name": "tocha", "point": true, "x": 40, "y": 8,
          "properties": [
            { "name": "tipo", "type": "string", "value": "luz" }
            {{extraProperties}}
          ] }
        """;

    [Fact]
    public void Read_LightPoint_WithRadiusAndColor()
    {
        var point = LightPoint("""
            , { "name": "raio", "type": "int", "value": 2 },
              { "name": "cor", "type": "color", "value": "#ffaabbcc" }
            """);

        var map = TmjZoneReader.Read(Map(points: $"{ValidPoint}, {point}"), Source);

        Assert.Equal(new ZoneLight(40f, 8f, 2, new ZoneColor(0xAA, 0xBB, 0xCC)), Assert.Single(map.LightPoints));
        Assert.Equal(ZonePointType.Entry, Assert.Single(map.Points).Type);
    }

    [Fact]
    public void Read_LightPoint_WithoutRadiusAndColor_UsesDefaults()
    {
        var map = TmjZoneReader.Read(Map(points: LightPoint("""
            , { "name": "cor", "type": "color", "value": "" }
            """)), Source);

        Assert.Equal(
            new ZoneLight(40f, 8f, ZoneLights.DefaultRadiusTiles, ZoneLights.DefaultColor),
            Assert.Single(map.LightPoints));
        Assert.Empty(map.Points);
    }

    [Theory]
    [InlineData(""", { "name": "raio", "type": "int", "value": 0 }""", "'raio'", "igual a 0")]
    [InlineData(""", { "name": "raio", "type": "string", "value": "3" }""", "'raio'", "do tipo \"string\"")]
    [InlineData(""", { "name": "cor", "type": "color", "value": "laranja" }""", "'cor'", "'laranja'")]
    [InlineData(""", { "name": "cor", "type": "string", "value": "#ffb45a" }""", "'cor'", "do tipo \"string\"")]
    public void Read_LightPointWithWrongRadiusOrColor_IsRejected(string extra, string property, string expected)
    {
        var ex = Rejects(Map(points: LightPoint(extra)));

        Assert.Contains(property, ex.Message);
        Assert.Contains("'tocha'", ex.Message);
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Read_UnknownPointType_MentionsLight()
    {
        var ex = Rejects(Map(points: MonsterPoint(type: "vela")));

        Assert.Contains("'luz'", ex.Message);
    }

    [Fact]
    public void Read_IgnoresOtherLayers()
    {
        var map = TmjZoneReader.Read(
            Map(extraLayers: """, { "name": "outra", "type": "imagelayer" }"""),
            Source);

        Assert.Equal(2, map.Grid.Width);
    }

    [Fact]
    public void Read_InfiniteMap_IsRejected()
    {
        var ex = Rejects(Map(infinite: "true"));

        Assert.Contains("'infinite'", ex.Message);
    }

    [Fact]
    public void Read_OtherOrientation_IsRejected()
    {
        var ex = Rejects(Map(orientation: "\"isometric\""));

        Assert.Contains("'isometric'", ex.Message);
        Assert.Contains("'orthogonal'", ex.Message);
    }

    [Fact]
    public void Read_SixteenPixelTile_IsRejected()
    {
        var ex = Rejects(Map(tileWidth: "16", tileHeight: "16"));

        Assert.Contains("'tilewidth'", ex.Message);
        Assert.Contains("16", ex.Message);
        Assert.Contains("32", ex.Message);
    }

    [Fact]
    public void Read_Base64LayerWithoutCompression_IsRejected()
    {
        var json = Map().Replace(
            "\"data\": [0, 1, 0, 0]",
            "\"encoding\": \"base64\", \"data\": \"AAAAAAEAAAAAAAAAAAAAAA==\"");

        var ex = Rejects(json);

        Assert.Contains("CSV", ex.Message);
    }

    [Fact]
    public void Read_MonsterPointWithoutId_IsRejected()
    {
        var point = """
            { "id": 3, "name": "lobo", "point": true, "x": 0, "y": 0,
              "properties": [ { "name": "tipo", "type": "string", "value": "monstro" } ] }
            """;

        var ex = Rejects(Map(points: point));

        Assert.Contains("'id'", ex.Message);
        Assert.Contains("'lobo'", ex.Message);
    }

    /// <summary>Ponto <c>monstro</c> 'lobo' no tile (0, 0), com propriedades extras.</summary>
    private static string MonsterPoint(string extraProperties = "", string type = "monstro") => $$"""
        { "id": 3, "name": "lobo", "point": true, "x": 16, "y": 16,
          "properties": [
            { "name": "tipo", "type": "string", "value": "{{type}}" },
            { "name": "id", "type": "string", "value": "lobo-cinzento" }
            {{extraProperties}}
          ] }
        """;

    [Fact]
    public void Read_MonsterPoint_WithQuantityRadiusAndLevel()
    {
        var point = MonsterPoint("""
            , { "name": "quantidade", "type": "int", "value": 3 },
              { "name": "raio", "type": "int", "value": 2 },
              { "name": "nivel", "type": "int", "value": 4 }
            """);

        var map = TmjZoneReader.Read(Map(points: point), Source);

        Assert.Equal(
            new ZonePoint(0, 0, ZonePointType.Monster, "lobo-cinzento", Quantity: 3, Radius: 2, Level: 4),
            Assert.Single(map.Points));
    }

    [Fact]
    public void Read_MonsterPoint_WithoutQuantityRadiusAndLevel_UsesDefaults()
    {
        var map = TmjZoneReader.Read(Map(points: MonsterPoint()), Source);

        var point = Assert.Single(map.Points);
        Assert.Equal((1, 0, (int?)null), (point.Quantity, point.Radius, point.Level));
    }

    [Fact]
    public void Read_MinimumValues_AreAccepted()
    {
        var point = MonsterPoint("""
            , { "name": "quantidade", "type": "int", "value": 1 },
              { "name": "raio", "type": "int", "value": 0 },
              { "name": "nivel", "type": "int", "value": 1 }
            """);

        var read = Assert.Single(TmjZoneReader.Read(Map(points: point), Source).Points);

        Assert.Equal((1, 0, (int?)1), (read.Quantity, read.Radius, read.Level));
    }

    [Theory]
    [InlineData("quantidade", "0", "maior ou igual a 1")]
    [InlineData("quantidade", "-2", "maior ou igual a 1")]
    [InlineData("raio", "-1", "maior ou igual a 0")]
    [InlineData("nivel", "0", "maior ou igual a 1")]
    [InlineData("nivel", "2.5", "maior ou igual a 1")]
    [InlineData("nivel", "\"3\"", "maior ou igual a 1")]
    public void Read_MonsterPointValueBelowMinimumOrNotInteger_IsRejected(string name, string value, string expected)
    {
        var point = MonsterPoint($$""", { "name": "{{name}}", "type": "int", "value": {{value}} }""");

        var ex = Rejects(Map(points: point));

        Assert.Contains($"'{name}'", ex.Message);
        Assert.Contains("'lobo'", ex.Message);
        Assert.Contains(expected, ex.Message);
    }

    [Theory]
    [InlineData("quantidade", """ "type": "string", "value": "3" """, "do tipo \"string\"")]
    [InlineData("raio", """ "type": "float", "value": 1.5 """, "do tipo \"float\"")]
    [InlineData("nivel", """ "value": 2 """, "do tipo (sem tipo)")]
    public void Read_MonsterPointPropertyWithWrongType_IsRejected(string name, string body, string expected)
    {
        var point = MonsterPoint($$""", { "name": "{{name}}", {{body}} }""");

        var ex = Rejects(Map(points: point));

        Assert.Contains($"'{name}'", ex.Message);
        Assert.Contains(expected, ex.Message);
        Assert.Contains("'int'", ex.Message);
    }

    [Fact]
    public void Read_QuantityRadiusAndLevel_AreIgnoredOnOtherPointTypes()
    {
        var point = MonsterPoint(
            """, { "name": "quantidade", "type": "string", "value": "muitos" }, { "name": "nivel", "type": "int", "value": 0 }""",
            type: "npc");

        var read = Assert.Single(TmjZoneReader.Read(Map(points: point), Source).Points);

        Assert.Equal(new ZonePoint(0, 0, ZonePointType.Npc, "lobo-cinzento"), read);
    }

    [Fact]
    public void ReadFile_QuestPointsMap_ReadsLocalAndGatherPoints()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("pontos-de-missao.tmj"));

        Assert.Equal(
            new[]
            {
                new ZonePoint(1, 1, ZonePointType.Entry, null),
                new ZonePoint(4, 1, ZonePointType.Local, "marco-de-teste", Radius: 1),
                new ZonePoint(0, 4, ZonePointType.Local, "poco-de-teste"),
                new ZonePoint(4, 3, ZonePointType.Gather, "carta-do-comprador", RespawnSeconds: 30),
            },
            map.Points);
    }

    [Fact]
    public void Read_GatherPoint_IgnoresRadius_AndLocalIgnoresRespawn()
    {
        var gather = MonsterPoint(
            """, { "name": "reaparecimento", "type": "int", "value": 1 }, { "name": "raio", "type": "int", "value": 5 }""",
            type: "coleta");
        var local = MonsterPoint(""", { "name": "reaparecimento", "type": "int", "value": 0 }""", type: "local");

        Assert.Equal(
            new ZonePoint(0, 0, ZonePointType.Gather, "lobo-cinzento", RespawnSeconds: 1),
            Assert.Single(TmjZoneReader.Read(Map(points: gather), Source).Points));
        Assert.Equal(
            new ZonePoint(0, 0, ZonePointType.Local, "lobo-cinzento"),
            Assert.Single(TmjZoneReader.Read(Map(points: local), Source).Points));
    }

    [Theory]
    [InlineData("local")]
    [InlineData("coleta")]
    public void Read_QuestPointWithoutId_IsRejected(string type)
    {
        var point = $$"""
            { "id": 3, "name": "marco", "point": true, "x": 0, "y": 0,
              "properties": [ { "name": "tipo", "type": "string", "value": "{{type}}" },
                              { "name": "reaparecimento", "type": "int", "value": 5 } ] }
            """;

        var ex = Rejects(Map(points: point));

        Assert.Contains("'id'", ex.Message);
        Assert.Contains("'marco'", ex.Message);
    }

    [Theory]
    [InlineData("local")]
    [InlineData("coleta")]
    public void Read_QuestPointIdOutOfConvention_IsRejected(string type)
    {
        var point = $$"""
            { "id": 3, "name": "marco", "point": true, "x": 0, "y": 0,
              "properties": [ { "name": "tipo", "type": "string", "value": "{{type}}" },
                              { "name": "id", "type": "string", "value": "Marco_Velho" },
                              { "name": "reaparecimento", "type": "int", "value": 5 } ] }
            """;

        var ex = Rejects(Map(points: point));

        Assert.Contains("'Marco_Velho'", ex.Message);
        Assert.Contains("convenção de id", ex.Message);
    }

    [Fact]
    public void Read_GatherPointWithoutRespawn_IsRejected()
    {
        var ex = Rejects(Map(points: MonsterPoint(type: "coleta")));

        Assert.Contains("'reaparecimento'", ex.Message);
        Assert.Contains("'lobo'", ex.Message);
    }

    [Theory]
    [InlineData("coleta", "reaparecimento", "0", "maior ou igual a 1")]
    [InlineData("coleta", "reaparecimento", "\"30\"", "maior ou igual a 1")]
    [InlineData("local", "raio", "-1", "maior ou igual a 0")]
    public void Read_QuestPointValueBelowMinimum_IsRejected(string type, string name, string value, string expected)
    {
        var point = MonsterPoint($$""", { "name": "{{name}}", "type": "int", "value": {{value}} }""", type: type);

        var ex = Rejects(Map(points: point));

        Assert.Contains($"'{name}'", ex.Message);
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Read_UnknownPointType_IsRejected()
    {
        var point = """
            { "id": 3, "name": "bau", "point": true, "x": 0, "y": 0,
              "properties": [ { "name": "tipo", "type": "string", "value": "tesouro" } ] }
            """;

        var ex = Rejects(Map(points: point));

        Assert.Contains("'tesouro'", ex.Message);
    }

    [Fact]
    public void Read_PointThatIsNotAPoint_IsRejected()
    {
        var point = """
            { "id": 3, "name": "caixa", "x": 0, "y": 0, "width": 32, "height": 32,
              "properties": [ { "name": "tipo", "type": "string", "value": "entrada" } ] }
            """;

        Rejects(Map(points: point));
    }

    [Fact]
    public void Read_ExitNotAlignedToTiles_IsRejected()
    {
        var ex = Rejects(Map(exits: ValidExit.Replace("\"x\": 0", "\"x\": 10")));

        Assert.Contains("'x'", ex.Message);
    }

    [Fact]
    public void Read_ExitOutsideMap_IsRejected()
    {
        Rejects(Map(exits: ValidExit.Replace("\"width\": 32", "\"width\": 96")));
    }

    [Fact]
    public void Read_ExitWithStringCoordinateProperty_IsRejected()
    {
        var exit = ValidExit.Replace(
            "{ \"name\": \"destino_x\", \"type\": \"int\", \"value\": 1 }",
            "{ \"name\": \"destino_x\", \"type\": \"string\", \"value\": \"1\" }");

        var ex = Rejects(Map(exits: exit));

        Assert.Contains("'destino_x'", ex.Message);
    }

    [Fact]
    public void Read_DuplicateLayer_IsRejected()
    {
        var ex = Rejects(Map(extraLayers: """, { "name": "chao", "type": "tilelayer", "width": 2, "height": 2, "data": [1, 1, 1, 1] }"""));

        Assert.Contains("'chao'", ex.Message);
    }

    [Fact]
    public void Read_LayerWithWrongType_IsRejected()
    {
        var json = Map().Replace("\"name\": \"saidas\", \"type\": \"objectgroup\"", "\"name\": \"saidas\", \"type\": \"tilelayer\"");

        var ex = Rejects(json);

        Assert.Contains("'saidas'", ex.Message);
    }

    [Fact]
    public void Read_WrongTileCount_IsRejected()
    {
        Rejects(Map(collision: "[0, 1, 0]"));
    }

    [Fact]
    public void Read_MalformedJson_IsRejected()
    {
        var ex = Rejects("{ \"orientation\": ");

        Assert.IsAssignableFrom<System.Text.Json.JsonException>(ex.InnerException);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("{}")]
    [InlineData("{ \"orientation\": 1 }")]
    public void Read_NotAMap_IsRejected(string json)
    {
        Rejects(json);
    }

    /// <summary>Camada de tiles 2×2 em texto, para acrescentar ao mapa de <see cref="Map"/>.</summary>
    private static string TileLayer(string name, string data = "[0, 0, 0, 0]", string extra = "") =>
        $$""", { "name": "{{name}}", "type": "tilelayer", "width": 2, "height": 2, {{extra}} "data": {{data}} }""";

    [Fact]
    public void ReadFile_V2Map_ReadsTheNewLayers()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("v2-camadas.tmj"));

        Assert.NotNull(map.Ground2);
        Assert.NotNull(map.Objects);
        Assert.NotNull(map.Above);
        Assert.Equal((4, 3), (map.Ground2!.Width, map.Ground2.Height));
        Assert.Equal(2u, map.Ground2.GetGid(1, 0));
        Assert.Equal(2147483650u, map.Ground2.GetGid(3, 2));
        Assert.Equal(0u, map.Ground2.GetGid(0, 0));
        Assert.Equal(4u, map.Objects!.GetGid(2, 1));
        Assert.Equal(1073741828u, map.Objects.GetGid(0, 2));
        Assert.Equal(5u, map.Above!.GetGid(3, 0));
        Assert.Equal(3u, map.Decoration.GetGid(1, 1));
        Assert.Equal(new ZoneTilesetRef(1, "../tilesets/provisorio.tsj"), Assert.Single(map.Tilesets));
    }

    [Fact]
    public void ReadFile_V2Map_GridComesOnlyFromCollisionLayer()
    {
        var grid = TmjZoneReader.ReadFile(ZonePath("v2-camadas.tmj")).Grid;

        for (var y = 0; y < 3; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                Assert.Equal((x, y) == (0, 0), grid.IsBlocked(x, y));
            }
        }
    }

    [Fact]
    public void ReadFile_V2Map_DrawLayersFollowNameOrder()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("v2-camadas.tmj"));

        Assert.Equal(
            ["chao", "chao_2", "decoracao", "objetos", "acima"],
            map.DrawLayers().Select(l => l.Name));
    }

    [Fact]
    public void ReadFile_MapWithoutNewLayers_HasNullNewLayers()
    {
        var map = TmjZoneReader.ReadFile(ZonePath("valida.tmj"));

        Assert.Null(map.Ground2);
        Assert.Null(map.Objects);
        Assert.Null(map.Above);
        Assert.Equal(["chao", "decoracao"], map.DrawLayers().Select(l => l.Name));
    }

    [Theory]
    [InlineData("chao_2")]
    [InlineData("objetos")]
    [InlineData("acima")]
    public void Read_EachNewLayer_IsReadWithFlipBits(string name)
    {
        var map = TmjZoneReader.Read(Map(extraLayers: TileLayer(name, "[0, 7, 2147483656, 0]")), Source);

        var layer = name switch
        {
            "chao_2" => map.Ground2,
            "objetos" => map.Objects,
            _ => map.Above,
        };
        Assert.NotNull(layer);
        Assert.Equal(7u, layer!.GetGid(1, 0));
        Assert.Equal(2147483656u, layer.GetGid(0, 1));
        Assert.Equal(0u, layer.GetGid(1, 1));
        Assert.True(map.Grid.IsBlocked(1, 0));
        Assert.False(map.Grid.IsBlocked(0, 1));
    }

    [Theory]
    [InlineData("chao_2")]
    [InlineData("objetos")]
    [InlineData("acima")]
    public void Read_NewLayerRepeated_IsRejected(string name)
    {
        var ex = Rejects(Map(extraLayers: TileLayer(name) + TileLayer(name)));

        Assert.Contains($"'{name}'", ex.Message);
        Assert.Contains("aparece mais de uma vez", ex.Message);
    }

    [Theory]
    [InlineData("chao_2")]
    [InlineData("objetos")]
    [InlineData("acima")]
    public void Read_NewLayerAsObjectGroup_IsRejected(string name)
    {
        var ex = Rejects(Map(extraLayers: $$""", { "name": "{{name}}", "type": "objectgroup", "objects": [] }"""));

        Assert.Contains($"'{name}'", ex.Message);
        Assert.Contains("'tilelayer'", ex.Message);
    }

    [Theory]
    [InlineData("chao_2")]
    [InlineData("objetos")]
    [InlineData("acima")]
    public void Read_NewLayerWithOtherSize_IsRejected(string name)
    {
        var layer = $$""", { "name": "{{name}}", "type": "tilelayer", "width": 3, "height": 2, "data": [0, 0, 0, 0, 0, 0] }""";

        var ex = Rejects(Map(extraLayers: layer));

        Assert.Contains($"'{name}'", ex.Message);
        Assert.Contains("3×2", ex.Message);
    }

    [Theory]
    [InlineData("chao_2")]
    [InlineData("objetos")]
    [InlineData("acima")]
    public void Read_NewLayerInBase64_IsRejected(string name)
    {
        var ex = Rejects(Map(extraLayers: TileLayer(name, "\"AAAAAAEAAAAAAAAAAAAAAA==\"", "\"encoding\": \"base64\",")));

        Assert.Contains($"'{name}'", ex.Message);
        Assert.Contains("CSV", ex.Message);
    }
}
