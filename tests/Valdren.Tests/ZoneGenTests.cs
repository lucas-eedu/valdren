using System.Text;
using System.Text.Json;
using Valdren.Shared.World;
using Valdren.ZoneGen;

namespace Valdren.Tests;

/// <summary>
/// Testes do gerador de zonas v2, parte 1 (issue #144): terreno base,
/// transições, água, relevo, proteção, alcance, modo misto e validação; e
/// parte 2 (issue #145): caminhos, pontes, vau, vegetação, densidade,
/// carimbos e <c>colide</c> dos objetos.
/// </summary>
public sealed class ZoneGenTests
{
    private static readonly string Root = AppContext.BaseDirectory;
    private static readonly string CasesDir = Path.Combine(Root, "Geracao");
    private static readonly string StampsDir = Path.Combine(CasesDir, "carimbos");
    private static readonly string ExamplePath = Path.Combine(CasesDir, "exemplo.json");

    private static ZoneGenInputs LoadCase(string name) => ZoneGenCli.Load(Root, Path.Combine(CasesDir, name), StampsDir);

    private static GeneratedZone Generate(ZoneGenInputs inputs, int? seed = null)
    {
        var zone = seed is { } s ? inputs.Zone with { Seed = s } : inputs.Zone;
        return TerrainGenerator.Generate(inputs with { Zone = zone });
    }

    private static ZoneMap Reread(string json, string id = "exemplo") => ZoneGenCli.Verify(json, id, Root);

    private static (int Code, string Out, string Err) RunCli(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = ZoneGenCli.Run(args, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static string NewTempDir()
    {
        var dir = Path.Combine(Root, "saida-zonegen", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    private static int Index(GeneratedZone zone, int x, int y) => (y * zone.Width) + x;

    // ------------------------------------------------------------ determinismo

    [Fact]
    public void Mesma_semente_gera_os_mesmos_bytes()
    {
        var inputs = LoadCase("exemplo.json");
        var first = TmjWriter.Write(Generate(inputs));
        var second = TmjWriter.Write(Generate(LoadCase("exemplo.json")));

        Assert.Equal(Encoding.UTF8.GetBytes(first), Encoding.UTF8.GetBytes(second));
        Assert.DoesNotContain('\r', first);
    }

    [Fact]
    public void Sementes_diferentes_geram_chao_e_chao_2_diferentes()
    {
        var inputs = LoadCase("exemplo.json");
        var a = Generate(inputs, 1);
        var b = Generate(inputs, 2);

        Assert.NotEqual(a.Ground, b.Ground);
        Assert.NotEqual(a.Ground2, b.Ground2);
    }

    [Fact]
    public void Linha_de_comando_gera_os_mesmos_bytes_duas_vezes_e_igual_a_memoria()
    {
        var dir = NewTempDir();
        try
        {
            var first = Path.Combine(dir, "exemplo-1.tmj");
            var second = Path.Combine(dir, "outra", "exemplo-2.tmj");

            var run1 = RunCli(Root, "exemplo", "--config", ExamplePath, "--saida", first);
            var run2 = RunCli(Root, "exemplo", "--config", ExamplePath, "--saida", second);

            Assert.True(run1.Code == ZoneGenCli.ExitOk, run1.Err);
            Assert.True(run2.Code == ZoneGenCli.ExitOk, run2.Err);
            var bytes = File.ReadAllBytes(first);
            Assert.Equal(bytes, File.ReadAllBytes(second));
            Assert.Equal(Encoding.UTF8.GetBytes(TmjWriter.Write(Generate(LoadCase("exemplo.json")))), bytes);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ formato

    [Fact]
    public void Mapa_gerado_tem_96_por_96_tres_tilesets_e_camadas_em_csv()
    {
        var json = TmjWriter.Write(Generate(LoadCase("exemplo.json")));
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal(96, root.GetProperty("width").GetInt32());
        Assert.Equal(96, root.GetProperty("height").GetInt32());
        var tilesets = root.GetProperty("tilesets");
        Assert.Equal(3, tilesets.GetArrayLength());
        Assert.Equal(1, tilesets[0].GetProperty("firstgid").GetInt32());
        Assert.Equal("../tilesets/lpc-terreno.tsj", tilesets[0].GetProperty("source").GetString());
        Assert.Equal(1025, tilesets[1].GetProperty("firstgid").GetInt32());
        Assert.Equal("../tilesets/lpc-construcoes.tsj", tilesets[1].GetProperty("source").GetString());
        Assert.Equal(2049, tilesets[2].GetProperty("firstgid").GetInt32());
        Assert.Equal("../tilesets/lpc-objetos-diversos.tsj", tilesets[2].GetProperty("source").GetString());

        var names = new List<string>();
        foreach (var layer in root.GetProperty("layers").EnumerateArray())
        {
            names.Add(layer.GetProperty("name").GetString()!);
            if (layer.GetProperty("type").GetString() == "tilelayer")
            {
                Assert.False(layer.TryGetProperty("encoding", out _));
                Assert.False(layer.TryGetProperty("compression", out _));
                Assert.Equal(JsonValueKind.Array, layer.GetProperty("data").ValueKind);
                Assert.Equal(96 * 96, layer.GetProperty("data").GetArrayLength());
            }
        }

        Assert.Equal(new[] { "chao", "chao_2", "decoracao", "objetos", "acima", "colisao", "saidas", "pontos" }, names);
    }

    [Fact]
    public void Mapa_gerado_passa_pelos_leitores_do_servidor_com_o_caminho_logico()
    {
        var json = TmjWriter.Write(Generate(LoadCase("exemplo.json")));
        const string logical = "data/zones/exemplo.tmj";

        var map = TmjZoneReader.Read(json, logical);
        var tilesets = ZoneTilesetLoader.LoadAll(map, logical, path => File.ReadAllText(Path.Combine(Root, path)));
        var combined = ZoneCollision.Apply(map, tilesets, logical);

        Assert.Equal(3, tilesets.Count);
        Assert.Equal(96, combined.Grid.Width);
        Assert.NotNull(combined.Ground2);
        Assert.NotNull(combined.Objects);
        Assert.NotNull(combined.Above);
        Assert.Equal(3, combined.Exits.Count);
        Assert.Equal(6, combined.Points.Count);
    }

    [Fact]
    public void Propriedades_do_mapa_gerado_sem_luz()
    {
        var inputs = LoadCase("exemplo.json");
        var json = TmjWriter.Write(Generate(inputs));
        using var document = JsonDocument.Parse(json);
        var properties = document.RootElement.GetProperty("properties").EnumerateArray()
            .ToDictionary(p => p.GetProperty("name").GetString()!, p => p);

        Assert.Equal(new[] { "gerador", "provisorio", "semente" }, properties.Keys.ToArray());
        Assert.Equal("v2", properties["gerador"].GetProperty("value").GetString());
        Assert.Equal("string", properties["gerador"].GetProperty("type").GetString());
        Assert.True(properties["provisorio"].GetProperty("value").GetBoolean());
        Assert.Equal("bool", properties["provisorio"].GetProperty("type").GetString());
        Assert.Equal(inputs.Zone.Seed, properties["semente"].GetProperty("value").GetInt32());
        Assert.Equal("int", properties["semente"].GetProperty("type").GetString());
        Assert.DoesNotContain("luz_ambiente", json, StringComparison.Ordinal);

        var map = Reread(json);
        Assert.Null(map.AmbientLight);
        Assert.Empty(map.LightPoints);
    }

    // ------------------------------------------------------------ terreno

    [Fact]
    public void Grama_usa_os_tres_tiles_base_e_ha_manchas_no_chao_2()
    {
        var inputs = LoadCase("exemplo.json");
        var zone = Generate(inputs);
        var used = zone.Ground.Select(g => (int)g - 1).ToHashSet();
        foreach (var grass in inputs.Blocks.GrassBase)
        {
            Assert.Contains(grass, used);
        }

        foreach (var name in new[] { "terra", "cascalho_escuro", "grama_florida" })
        {
            var tiles = TilesOf(inputs.Blocks.Find(name)!);
            Assert.True(zone.Ground2.Any(g => g != 0 && tiles.Contains((int)g - 1)), $"sem mancha de '{name}' no chao_2");
            Assert.True(zone.Patches.Any(p => p.Block == name && p.Mask.Count() > 0), $"mancha '{name}' vazia");
        }
    }

    [Fact]
    public void Agua_usa_o_bloco_agua_na_grama_e_bloqueia_pela_propriedade_colide()
    {
        var inputs = LoadCase("exemplo.json");
        var water = inputs.Blocks.Find("agua_na_grama")!;
        var zone = Generate(inputs);
        var map = Reread(TmjWriter.Write(zone));
        var waterTiles = TilesOf(water);
        var cells = 0;

        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                var i = Index(zone, x, y);
                if (!zone.Water[x, y])
                {
                    Assert.DoesNotContain((int)zone.Ground[i] - 1, waterTiles);
                    continue;
                }

                cells++;
                var tile = (int)zone.Ground[i] - 1;
                Assert.Contains(tile, waterTiles);
                if (Transitions.RoleOf(zone.Water, x, y) == TileRole.Center)
                {
                    Assert.Equal(391, tile);
                }

                Assert.Equal(0u, zone.Collision[i]);
                Assert.True(map.Grid.IsBlocked(x, y), $"água livre em ({x}, {y})");
            }
        }

        Assert.True(cells > 200, $"pouca água: {cells}");
    }

    [Fact]
    public void Rio_tem_largura_variavel_e_a_travessia_e_andavel()
    {
        var zone = Generate(LoadCase("exemplo.json"));
        var widths = new HashSet<int>();
        for (var x = 2; x < 94; x++)
        {
            if (x is >= 24 and <= 36 or >= 54 and <= 74)
            {
                continue; // travessia e encontro com o riacho
            }

            var count = 0;
            for (var y = 30; y < 62; y++)
            {
                if (zone.Water[x, y])
                {
                    count++;
                }
            }

            if (count > 0)
            {
                widths.Add(count);
            }
        }

        Assert.True(widths.Count >= 2, $"larguras medidas: {string.Join(", ", widths)}");

        for (var y = 34; y <= 58; y++)
        {
            Assert.False(zone.Blocked[30, y], $"travessia bloqueada em (30, {y})");
        }
    }

    [Fact]
    public void Plato_tem_topo_andavel_borda_bloqueada_e_so_se_sobe_pelas_rampas()
    {
        var inputs = LoadCase("exemplo.json");
        var zone = Generate(inputs);
        var map = Reread(TmjWriter.Write(zone));

        Assert.True(zone.Plateau.Count() > 100);
        Assert.True(zone.Ramps.Count() > 0);
        var top = TerrainGenerator.TopCell(zone.Plateau, zone.PlateauRing)!.Value;

        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                if (zone.Ramps[x, y])
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"rampa bloqueada em ({x}, {y})");
                }
                else if (zone.PlateauRing[x, y])
                {
                    Assert.NotEqual(0u, zone.Collision[Index(zone, x, y)]);
                    Assert.True(map.Grid.IsBlocked(x, y));
                }
                else if (zone.Plateau[x, y] && zone.Objects[Index(zone, x, y)] == 0)
                {
                    // Fora as bases de objeto (que bloqueiam pelo 'colide'), o topo é andável.
                    Assert.False(map.Grid.IsBlocked(x, y), $"topo bloqueado em ({x}, {y})");
                }
            }
        }

        var entry = inputs.Zone.Points.First(p => p.Type == "entrada");
        var blocked = GridMask(map.Grid);
        Assert.True(Reachability.Flood(blocked, new[] { (entry.X, entry.Y) })[top.X, top.Y]);

        var withoutRamps = blocked.Clone();
        withoutRamps.UnionWith(zone.Ramps);
        Assert.False(Reachability.Flood(withoutRamps, new[] { (entry.X, entry.Y) })[top.X, top.Y]);
    }

    [Fact]
    public void Plato_sem_lista_de_rampas_ganha_duas_pela_semente()
    {
        var inputs = LoadCase("exemplo.json");
        var plateaus = inputs.Zone.Plateaus.Select(p => p with { Ramps = Array.Empty<RampConfig>() }).ToList();
        var zone = TerrainGenerator.Generate(inputs with { Zone = inputs.Zone with { Plateaus = plateaus } });

        Assert.True(zone.Ramps.Count() >= 2 * 3 * 3);
        Reread(TmjWriter.Write(zone));
    }

    // ------------------------------------------------------------ transições

    public static IEnumerable<object[]> TransitionSeeds() =>
        new[] { 1440, 1, 2, 3, 17, 99, 2024, 31337 }.Select(s => new object[] { s });

    [Theory]
    [MemberData(nameof(TransitionSeeds))]
    public void Nenhuma_quina_sem_transicao(int seed)
    {
        var inputs = LoadCase("exemplo.json");
        AssertTransitions(inputs, Generate(inputs, seed));
    }

    [Fact]
    public void Nenhuma_quina_sem_transicao_com_passagem_aberta()
    {
        var inputs = LoadCase("rio-sem-travessia.json");
        AssertTransitions(inputs, Generate(inputs));
    }

    private static void AssertTransitions(ZoneGenInputs inputs, GeneratedZone zone)
    {
        var layers = new (string Name, uint[] Tiles, string[] Blocks)[]
        {
            ("chao", zone.Ground, new[] { inputs.Terrain.WaterBlock }),
            ("chao_2", zone.Ground2, inputs.Blocks.Blocks.Select(b => b.Name).Where(n => n != "grama").ToArray()),
            ("decoracao", zone.Decoration, new[] { inputs.Terrain.RampBlock }),
        };

        foreach (var (layerName, tiles, blockNames) in layers)
        {
            foreach (var name in blockNames)
            {
                var block = inputs.Blocks.Find(name)!;
                var set = TilesOf(block);
                var mask = new Mask(zone.Width, zone.Height);
                for (var y = 0; y < zone.Height; y++)
                {
                    for (var x = 0; x < zone.Width; x++)
                    {
                        var gid = tiles[Index(zone, x, y)];
                        mask[x, y] = gid != 0 && set.Contains((int)gid - 1);
                    }
                }

                for (var y = 0; y < zone.Height; y++)
                {
                    for (var x = 0; x < zone.Width; x++)
                    {
                        if (!mask[x, y])
                        {
                            continue;
                        }

                        var role = Transitions.RoleOf(mask, x, y);
                        var where = $"camada '{layerName}', bloco '{name}', tile ({x}, {y}), semente {zone.Config.Seed}";
                        Assert.True(role != TileRole.None, $"sem peça válida: {where}");
                        Assert.False(
                            (!mask.InOrOutside(x, y - 1) && !mask.InOrOutside(x, y + 1))
                            || (!mask.InOrOutside(x - 1, y) && !mask.InOrOutside(x + 1, y)),
                            $"faixa de 1 tile: {where}");

                        var tile = (int)tiles[Index(zone, x, y)] - 1;
                        if (role == TileRole.Center)
                        {
                            var allowed = block.HasRealVariations
                                ? block.Variations.Append(block.Roles[TileRole.Center])
                                : new[] { block.Roles[TileRole.Center] };
                            Assert.True(allowed.Contains(tile), $"miolo com tile {tile}: {where}");
                        }
                        else
                        {
                            Assert.True(block.Roles[role] == tile, $"papel {role} com tile {tile}, esperado {block.Roles[role]}: {where}");
                        }
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------ alcance

    [Fact]
    public void Alcance_com_cinquenta_sementes()
    {
        var inputs = LoadCase("exemplo.json");
        for (var seed = 1; seed <= 50; seed++)
        {
            var zone = Generate(inputs, seed * 7919);
            var map = Reread(TmjWriter.Write(zone));
            AssertReachable(map, seed);
        }
    }

    [Fact]
    public void Rio_sem_travessia_ganha_passagem_aberta()
    {
        var inputs = LoadCase("rio-sem-travessia.json");
        var zone = Generate(inputs);

        Assert.True(zone.PassagesOpened > 0);
        Assert.True(zone.Water.Count() > 50);
        AssertReachable(Reread(TmjWriter.Write(zone), "rio-sem-travessia"), inputs.Zone.Seed);
    }

    private static void AssertReachable(ZoneMap map, int seed)
    {
        var blocked = GridMask(map.Grid);
        var entry = map.Points.First(p => p.Type == ZonePointType.Entry);
        var reached = Reachability.Flood(blocked, new[] { (entry.X, entry.Y) });

        foreach (var exit in map.Exits)
        {
            var any = false;
            for (var y = exit.Y; y < exit.Y + exit.Height; y++)
            {
                for (var x = exit.X; x < exit.X + exit.Width; x++)
                {
                    any |= reached[x, y];
                }
            }

            Assert.True(any, $"saída para '{exit.DestinationZone}' inalcançável com a semente {seed}");
        }

        foreach (var point in map.Points)
        {
            Assert.False(map.Grid.IsBlocked(point.X, point.Y), $"ponto bloqueado em ({point.X}, {point.Y}), semente {seed}");
            Assert.True(reached[point.X, point.Y], $"ponto inalcançável em ({point.X}, {point.Y}), semente {seed}");
            Assert.DoesNotContain(map.Exits, e => point.X >= e.X && point.X < e.X + e.Width && point.Y >= e.Y && point.Y < e.Y + e.Height);
        }
    }

    // ------------------------------------------------------------ modo misto

    [Fact]
    public void Zona_ajustada_a_mao_e_recusada_sem_mudar_o_arquivo()
    {
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "ajustada.tmj");
            File.Copy(Path.Combine(CasesDir, "ajustada.tmj"), target);
            var before = File.ReadAllBytes(target);

            var run = RunCli(Root, "exemplo", "--config", ExamplePath, "--saida", target);

            Assert.Equal(ZoneGenCli.ExitAdjusted, run.Code);
            Assert.Contains(target, run.Err, StringComparison.Ordinal);
            Assert.Contains("ajustada_a_mao", run.Err, StringComparison.Ordinal);
            Assert.Contains("apague o arquivo", run.Err, StringComparison.Ordinal);
            Assert.Equal(before, File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Nao_existe_opcao_para_forcar()
    {
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "ajustada.tmj");
            File.Copy(Path.Combine(CasesDir, "ajustada.tmj"), target);
            var before = File.ReadAllBytes(target);

            var run = RunCli(Root, "exemplo", "--config", ExamplePath, "--saida", target, "--forcar");

            Assert.NotEqual(ZoneGenCli.ExitOk, run.Code);
            Assert.Equal(before, File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Arquivo_existente_sem_a_marca_e_sobrescrito()
    {
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "velha.tmj");
            var old = File.ReadAllText(Path.Combine(CasesDir, "ajustada.tmj")).Replace("\"value\": true", "\"value\": false", StringComparison.Ordinal);
            File.WriteAllText(target, old);

            var run = RunCli(Root, "exemplo", "--config", ExamplePath, "--saida", target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            Assert.Contains("\"gerador\"", File.ReadAllText(target), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ validação

    [Theory]
    [InlineData("ponto-luz.json", "fogueira")]
    [InlineData("ponto-fora-do-mapa.json", "pontos[0].y")]
    [InlineData("saida-fora-do-mapa.json", "saidas[0].largura")]
    [InlineData("rio-sem-pontos.json", "rios[0].pontos")]
    [InlineData("sem-semente.json", "semente")]
    [InlineData("mancha-bloco-inexistente.json", "manchas[0].bloco")]
    public void Configuracao_invalida_sai_com_codigo_2_citando_arquivo_e_campo(string file, string field)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(CasesDir, file);
            var target = Path.Combine(dir, "saida.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target);

            Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
            Assert.Contains(config, run.Err, StringComparison.Ordinal);
            Assert.Contains(field, run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Ponto_luz_e_recusado_citando_o_tipo()
    {
        var run = RunCli(Root, "teste", "--config", Path.Combine(CasesDir, "ponto-luz.json"), "--saida", Path.Combine(Root, "saida-zonegen", "nunca.tmj"));

        Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
        Assert.Contains("'luz'", run.Err, StringComparison.Ordinal);
        Assert.Contains("pontos[1]", run.Err, StringComparison.Ordinal);
    }

    [Fact]
    public void Bloco_inexistente_em_terreno_json_e_recusado()
    {
        var path = Path.Combine(Root, "data", "geracao", "terreno.json");
        var text = File.ReadAllText(path).Replace("\"blocoPlato\": \"cascalho_escuro\"", "\"blocoPlato\": \"neve\"", StringComparison.Ordinal);
        var blocks = TerrainBlocks.Parse(File.ReadAllText(Path.Combine(Root, "data", "tilesets", "lpc-terreno-blocos.json")), "blocos");
        var objects = WorldObjectCatalog.Parse(File.ReadAllText(Path.Combine(Root, "data", "tilesets", "lpc-objetos.json")), "objetos", GeneratorTilesets.Load(Root));

        var ex = Assert.Throws<ConfigException>(() => ZoneGenConfig.ParseTerrain(text, path, blocks, objects));

        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
        Assert.Contains("blocoPlato", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Saidas_sem_nome_para_o_mesmo_destino_ganham_sufixo_na_ordem_do_arquivo()
    {
        var terrainPath = Path.Combine(Root, "data", "geracao", "terreno.json");
        var blocks = TerrainBlocks.Parse(File.ReadAllText(Path.Combine(Root, "data", "tilesets", "lpc-terreno-blocos.json")), "blocos");
        var objects = WorldObjectCatalog.Parse(File.ReadAllText(Path.Combine(Root, "data", "tilesets", "lpc-objetos.json")), "objetos", GeneratorTilesets.Load(Root));
        var terrain = ZoneGenConfig.ParseTerrain(File.ReadAllText(terrainPath), terrainPath, blocks, objects);
        const string json = """
            {
              "semente": 3,
              "largura": 40,
              "altura": 40,
              "saidas": [
                { "x": 2, "y": 0, "largura": 4, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 10, "destino_y": 10 },
                { "nome": "portao_leste", "x": 10, "y": 0, "largura": 4, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 11, "destino_y": 10 },
                { "x": 18, "y": 0, "largura": 4, "altura": 2, "destino_zona": "bosque-sul", "destino_x": 12, "destino_y": 10 },
                { "x": 26, "y": 0, "largura": 4, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 13, "destino_y": 10 },
                { "x": 34, "y": 0, "largura": 4, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 14, "destino_y": 10 }
              ],
              "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 20, "y": 30 } ]
            }
            """;

        var zone = ZoneGenConfig.ParseZone(json, "saidas-sem-nome.json", terrain, blocks, objects);

        Assert.Equal(
            new[] { "saida_vau-do-tharn", "portao_leste", "saida_bosque-sul", "saida_vau-do-tharn_2", "saida_vau-do-tharn_3" },
            zone.Exits.Select(e => e.Name).ToArray());
    }

    [Fact]
    public void Uso_errado_sai_com_codigo_2()
    {
        Assert.Equal(ZoneGenCli.ExitConfig, RunCli().Code);
        Assert.Equal(ZoneGenCli.ExitConfig, RunCli(Root, "Id Inválido").Code);
        Assert.Equal(ZoneGenCli.ExitConfig, RunCli(Root, "exemplo", "--config").Code);
    }

    [Fact]
    public void Terreno_json_e_provisorio()
    {
        var text = File.ReadAllText(Path.Combine(Root, "data", "geracao", "terreno.json"));
        using var document = JsonDocument.Parse(text);
        Assert.True(document.RootElement.GetProperty("provisorio").GetBoolean());
    }

    [Fact]
    public void Gerador_nao_usa_random_nem_hashcode()
    {
        var dir = new DirectoryInfo(Root);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Valdren.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var sources = Directory.GetFiles(Path.Combine(dir!.FullName, "tools", "Valdren.ZoneGen"), "*.cs", SearchOption.TopDirectoryOnly);
        Assert.NotEmpty(sources);
        foreach (var file in sources)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("new Random", text, StringComparison.Ordinal);
            Assert.DoesNotContain("System.Random", text, StringComparison.Ordinal);
            Assert.DoesNotContain("HashCode", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Terreno_json_tem_os_campos_da_parte_2()
    {
        var text = File.ReadAllText(Path.Combine(Root, "data", "geracao", "terreno.json"));
        using var document = JsonDocument.Parse(text);
        var root = document.RootElement;

        foreach (var field in new[] { "caminho", "vegetacao", "pontes", "densidade", "acabamento" })
        {
            Assert.True(root.TryGetProperty(field, out _), $"falta '{field}'");
        }
    }

    // ------------------------------------------------------------ caminhos

    public static IEnumerable<object[]> PathCases() =>
        new[] { "exemplo.json", "caminho-vau.json", "caminho-ponte.json", "carimbo-praca.json" }.Select(c => new object[] { c });

    [Theory]
    [MemberData(nameof(PathCases))]
    public void Caminhos_ligam_todos_os_alvos_so_por_caminho_ponte_e_vau(string file)
    {
        var inputs = LoadCase(file);
        var zone = Generate(inputs);
        var map = Reread(TmjWriter.Write(zone));
        var walk = WalkablePath(zone);
        var targets = Paths.Targets(zone.Config, zone.Reserved);
        Assert.True(targets.Count >= 2);

        var free = new Mask(zone.Width, zone.Height);
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                free[x, y] = !walk[x, y];
                if (walk[x, y])
                {
                    Assert.False(map.Grid.IsBlocked(x, y), $"caminho bloqueado em ({x}, {y}) em {file}");
                }
            }
        }

        var reached = Reachability.Flood(free, new[] { (targets[0].X, targets[0].Y) });
        foreach (var target in targets)
        {
            Assert.True(reached[target.X, target.Y], $"{target.Label} fora da rede de caminhos em {file}");
        }

        // Os pontos 'monstro' não são alvo.
        Assert.DoesNotContain(targets, t => t.Label.Contains("lobos", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(PathCases))]
    public void Caminhos_tem_largura_minima_2_e_nao_passam_por_agua_nem_borda(string file)
    {
        var zone = Generate(LoadCase(file));
        var walk = WalkablePath(zone);
        var crossing = zone.BridgeMask.Clone();
        crossing.UnionWith(zone.FordMask);
        crossing = crossing.Dilate(1);

        foreach (var line in zone.PathLines)
        {
            foreach (var (x, y) in line)
            {
                Assert.False(zone.Water[x, y], $"traçado na água em ({x}, {y}) em {file}");
                Assert.False(zone.PlateauRing[x, y] && !zone.Ramps[x, y], $"traçado na borda do platô em ({x}, {y}) em {file}");
                if (crossing[x, y])
                {
                    continue;
                }

                var wide = false;
                for (var oy = -1; oy <= 0 && !wide; oy++)
                {
                    for (var ox = -1; ox <= 0 && !wide; ox++)
                    {
                        wide = walk[x + ox, y + oy] && walk[x + ox + 1, y + oy] && walk[x + ox, y + oy + 1] && walk[x + ox + 1, y + oy + 1];
                    }
                }

                Assert.True(wide, $"caminho com menos de 2 tiles de largura em ({x}, {y}) em {file}");
            }
        }
    }

    [Fact]
    public void Caminho_longo_nao_e_reto()
    {
        var zone = Generate(LoadCase("exemplo.json"));
        var longest = zone.PathLines.OrderByDescending(l => l.Count).First();
        var (ax, ay) = longest[0];
        var (bx, by) = longest[^1];
        var length = Math.Sqrt(((bx - ax) * (bx - ax)) + ((by - ay) * (by - ay)));
        Assert.True(length > 20, $"traçado curto: {length}");

        var deviation = longest.Max(c => Math.Abs(((bx - ax) * (ay - c.Y)) - ((ax - c.X) * (by - ay))) / length);
        Assert.True(deviation >= 2, $"traçado quase reto: desvio máximo {deviation}");
    }

    [Fact]
    public void Cruzamento_com_carimbo_de_ponte_cola_a_ponte_andavel()
    {
        var inputs = LoadCase("caminho-ponte.json");
        var zone = Generate(inputs);
        var map = Reread(TmjWriter.Write(zone), "caminho-ponte");

        Assert.Empty(zone.Warnings);
        Assert.Equal(0, zone.FordMask.Count());
        var bridge = Assert.Single(zone.StampAreas);
        Assert.Equal("teste-ponte-horizontal", bridge.Name);
        var stamp = inputs.Stamps[bridge.Name];
        for (var y = 0; y < bridge.Height; y++)
        {
            for (var x = 0; x < bridge.Width; x++)
            {
                var i = Index(zone, bridge.X + x, bridge.Y + y);
                Assert.Equal(stamp.Get("chao", x, y), zone.Ground[i]);

                // O acabamento (#225) refaz a peça do papel onde o caminho
                // encosta na ponte; o bloco do chao_2 continua o do carimbo.
                var block = inputs.Blocks.Blocks.First(b => TilesOf(b).Contains((int)stamp.Get("chao_2", x, y) - 1));
                Assert.Contains((int)zone.Ground2[i] - 1, TilesOf(block));
                Assert.False(map.Grid.IsBlocked(bridge.X + x, bridge.Y + y), $"ponte bloqueada em ({bridge.X + x}, {bridge.Y + y})");
            }
        }

        AssertReachable(map, inputs.Zone.Seed);
    }

    [Fact]
    public void Cruzamento_sem_carimbo_de_ponte_vira_vau_com_aviso_e_codigo_0()
    {
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "caminho-vau.tmj");
            var run = RunCli(Root, "caminho-vau", "--config", Path.Combine(CasesDir, "caminho-vau.json"), "--saida", target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            Assert.Contains("Aviso: cruzamento de água em (", run.Out, StringComparison.Ordinal);
            Assert.Contains("sem carimbo de ponte que sirva; aberto um vau de areia.", run.Out, StringComparison.Ordinal);

            var inputs = LoadCase("caminho-vau.json");
            var zone = Generate(inputs);
            Assert.True(zone.FordMask.Count() > 0);
            Assert.Empty(zone.StampAreas);
            var map = Reread(TmjWriter.Write(zone), "caminho-vau");
            for (var y = 0; y < zone.Height; y++)
            {
                for (var x = 0; x < zone.Width; x++)
                {
                    if (zone.FordMask[x, y])
                    {
                        Assert.False(zone.Water[x, y], $"vau com água em ({x}, {y})");
                        Assert.False(map.Grid.IsBlocked(x, y), $"vau bloqueado em ({x}, {y})");
                    }
                }
            }

            AssertReachable(map, inputs.Zone.Seed);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ vegetação

    [Fact]
    public void Vegetacao_tem_floresta_na_borda_e_nas_areas_e_objetos_soltos_no_campo()
    {
        var inputs = LoadCase("exemplo.json");
        var zone = Generate(inputs);
        var border = inputs.Terrain.Vegetation.ForestBorder;
        var inBorder = 0;
        var inArea = 0;
        var inField = 0;
        foreach (var placed in zone.PlacedObjects)
        {
            var obj = inputs.Objects.Find(placed.Name)!;
            var ax = placed.X + obj.Anchor.Dx;
            var ay = placed.Y + obj.Anchor.Dy;
            if (ax < border || ay < border || ax >= zone.Width - border || ay >= zone.Height - border)
            {
                inBorder++;
            }
            else if (inputs.Zone.Forests.Any(f => f.Contains(ax, ay)))
            {
                inArea++;
            }
            else
            {
                inField++;
            }
        }

        Assert.True(inBorder > 50, $"pouca floresta na borda: {inBorder}");
        Assert.True(inArea > 3, $"pouca floresta na área: {inArea}");
        Assert.True(inField > 3, $"poucos objetos no campo: {inField}");
    }

    [Fact]
    public void Nenhum_objeto_sobre_caminho_agua_pontos_saidas_ou_clareiras()
    {
        var inputs = LoadCase("exemplo.json");
        var zone = Generate(inputs);
        var forbidden = zone.PathMask.Clone();
        forbidden.UnionWith(zone.BridgeMask);
        forbidden.UnionWith(zone.FordMask);
        forbidden.UnionWith(zone.Water);
        forbidden.UnionWith(zone.Reserved);
        forbidden.UnionWith(zone.Clearings);
        var radius = inputs.Terrain.PointProtection;
        foreach (var p in inputs.Zone.Points)
        {
            Mark(forbidden, p.X - radius, p.Y - radius, p.X + radius, p.Y + radius);
        }

        var margin = inputs.Terrain.ExitProtection;
        foreach (var e in inputs.Zone.Exits)
        {
            Mark(forbidden, e.X - margin, e.Y - margin, e.X + e.Width - 1 + margin, e.Y + e.Height - 1 + margin);
        }

        Assert.True(zone.Clearings.Count() > 0);
        var cells = 0;
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                var i = Index(zone, x, y);
                if (zone.Objects[i] == 0 && zone.Above[i] == 0)
                {
                    continue;
                }

                cells++;
                Assert.False(forbidden[x, y], $"objeto em célula proibida ({x}, {y})");
            }
        }

        Assert.True(cells > 100);
    }

    [Fact]
    public void Objetos_sem_licenca_ou_fora_da_grade_nunca_aparecem()
    {
        var inputs = LoadCase("exemplo.json");
        var allowed = inputs.Objects.Objects.Where(o => o.Usable).SelectMany(o => o.Cells).Select(c => c.Gid).ToHashSet();
        Assert.Contains(inputs.Objects.Objects, o => !o.LicenseChecked);
        Assert.Contains(inputs.Objects.Objects, o => !o.OnGrid);

        foreach (var seed in new[] { 1, 2, 3 })
        {
            var zone = Generate(inputs, seed);
            foreach (var gid in zone.Objects.Concat(zone.Above).Where(g => g != 0))
            {
                Assert.Contains(gid, allowed);
            }
        }
    }

    [Theory]
    [InlineData("tenda", "licencaConferida")]
    [InlineData("pinheiro_tronco", "grade de 32 px")]
    [InlineData("ponte_madeira", "grade de 32 px")]
    [InlineData("objeto_inexistente", "não existe")]
    public void Objeto_nao_utilizavel_na_vegetacao_e_recusado_com_codigo_2(string name, string reason)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "vegetacao-ruim.json");
            File.WriteAllText(config, $$"""
                {
                  "semente": 3,
                  "largura": 40,
                  "altura": 40,
                  "vegetacao": {
                    "bordaFloresta": 4,
                    "densidadeFloresta": 0.3,
                    "densidadeCampo": 0.01,
                    "objetosFloresta": [ { "objeto": "carvalho", "peso": 1 } ],
                    "objetosCampo": [ { "objeto": "{{name}}", "peso": 1 } ]
                  },
                  "saidas": [ { "nome": "saida_norte", "x": 16, "y": 0, "largura": 8, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 80, "destino_y": 155 } ],
                  "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 20, "y": 30 } ]
                }
                """);
            var target = Path.Combine(dir, "saida.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target);

            Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
            Assert.Contains(config, run.Err, StringComparison.Ordinal);
            Assert.Contains("vegetacao.objetosCampo[0].objeto", run.Err, StringComparison.Ordinal);
            Assert.Contains(reason, run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ densidade

    [Fact]
    public void Densidade_minima_com_vinte_sementes()
    {
        var inputs = LoadCase("exemplo.json");
        for (var seed = 1; seed <= 20; seed++)
        {
            var zone = Generate(inputs, seed * 104729);
            var failing = Density.FailingWindows(zone, inputs.Blocks);
            Assert.True(failing.Count == 0, $"semente {zone.Config.Seed}: {failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
        }
    }

    [Theory]
    [InlineData("caminho-ponte.json")]
    [InlineData("caminho-vau.json")]
    [InlineData("carimbo-praca.json")]
    public void Nenhum_mapa_gerado_sai_com_janela_so_de_grama_lisa(string file)
    {
        // Conferência depois da última retirada de objetos para o alcance:
        // nenhuma semente pode gravar um mapa com janela falhando.
        var inputs = LoadCase(file);
        for (var seed = 1; seed <= 10; seed++)
        {
            var zone = Generate(inputs, seed * 7919);
            var failing = Density.FailingWindows(zone, inputs.Blocks);
            Assert.True(failing.Count == 0, $"{file}, semente {zone.Config.Seed}: {failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
        }
    }

    [Fact]
    public void Teste_de_densidade_acha_janela_so_de_grama_lisa_e_respeita_clareira()
    {
        const int Size = 24;
        var ground = Enumerable.Repeat(182u, Size * Size).ToArray();
        var empty = new uint[Size * Size];
        var grass = new[] { 181, 182, 183 };
        var clearings = new Mask(Size, Size);

        var failing = Density.FailingWindows(Size, Size, 20, ground, empty, empty, empty, empty, grass, clearings);
        Assert.Equal(25, failing.Count);
        Assert.Equal((0, 0), failing[0]);

        clearings[12, 12] = true;
        Assert.Empty(Density.FailingWindows(Size, Size, 20, ground, empty, empty, empty, empty, grass, clearings));
    }

    // ------------------------------------------------------------ carimbos

    [Fact]
    public void Carimbo_aparece_com_todas_as_camadas_e_gids_remapeados()
    {
        var inputs = LoadCase("carimbo-praca.json");
        var zone = Generate(inputs);
        var map = Reread(TmjWriter.Write(zone), "carimbo-praca");
        var area = Assert.Single(zone.StampAreas);
        Assert.Equal(("teste-praca", 21, 22, 6, 6), area);

        // Remapeamento: no carimbo o terreno tem firstgid 1025 e as construções, 1.
        Assert.Equal(182u, zone.Ground[Index(zone, 21, 22)]);
        Assert.Equal(80u, zone.Ground2[Index(zone, 21, 22)]);
        Assert.Equal(113u, zone.Ground2[Index(zone, 23, 24)]);
        Assert.Equal(1025u + 285, zone.Objects[Index(zone, 22, 24)]);
        Assert.Equal(1025u + 319, zone.Objects[Index(zone, 24, 25)]);
        Assert.Equal(1025u + 765, zone.Objects[Index(zone, 26, 23)]);
        Assert.Equal(1025u + 733, zone.Above[Index(zone, 26, 22)]);
        Assert.Equal(122u, zone.Collision[Index(zone, 21, 27)]);

        Assert.True(map.Grid.IsBlocked(21, 27), "colisão do carimbo");
        for (var x = 22; x <= 24; x++)
        {
            Assert.True(map.Grid.IsBlocked(x, 25), $"base dos barris livre em ({x}, 25)");
        }

        Assert.True(map.Grid.IsBlocked(26, 23), "base da tocha");
        Assert.False(map.Grid.IsBlocked(23, 23));

        // Nada gerado na área reservada (retângulo mais 1 tile).
        for (var y = 21; y <= 28; y++)
        {
            for (var x = 20; x <= 27; x++)
            {
                var i = Index(zone, x, y);
                Assert.False(zone.Water[x, y], $"água na área do carimbo ({x}, {y})");
                Assert.False(zone.PathMask[x, y], $"caminho na área do carimbo ({x}, {y})");
                var inside = x >= 21 && x <= 26 && y >= 22 && y <= 27;
                if (!inside)
                {
                    Assert.Equal(0u, zone.Ground2[i]);
                    Assert.Equal(0u, zone.Objects[i]);
                    Assert.Equal(0u, zone.Above[i]);
                    Assert.Equal(0u, zone.Decoration[i]);
                }
            }
        }

        Assert.DoesNotContain(zone.PlacedObjects, p => p.X <= 27 && p.X + 3 >= 20 && p.Y <= 28 && p.Y + 4 >= 21
            && inputs.Objects.Find(p.Name)!.Cells.Any(c => p.X + c.Dx >= 20 && p.X + c.Dx <= 27 && p.Y + c.Dy >= 21 && p.Y + c.Dy <= 28));
        AssertReachable(map, inputs.Zone.Seed);
    }

    public static IEnumerable<object[]> BadStamps() => new[]
    {
        new object[] { "fora-do-mapa", """[ { "arquivo": "teste-praca", "x": 45, "y": 20 } ]""", null!, "teste-praca.tmj" },
        new object[] { "sobre-saida", """[ { "arquivo": "teste-praca", "x": 18, "y": 0 } ]""", null!, "teste-praca.tmj" },
        new object[] { "cruzado", """[ { "arquivo": "teste-praca", "x": 10, "y": 20 }, { "arquivo": "teste-praca", "x": 13, "y": 22 } ]""", null!, "teste-praca.tmj" },
        new object[] { "ausente", """[ { "arquivo": "nao-existe", "x": 10, "y": 20 } ]""", null!, "nao-existe.tmj" },
        new object[] { "tileset", """[ { "arquivo": "teste-ruim", "x": 10, "y": 20 } ]""", "tileset", "teste-ruim.tmj" },
        new object[] { "espelhado", """[ { "arquivo": "teste-ruim", "x": 10, "y": 20 } ]""", "espelhado", "teste-ruim.tmj" },
    };

    [Theory]
    [MemberData(nameof(BadStamps))]
    public void Carimbo_invalido_e_recusado_com_codigo_2_citando_o_arquivo(string label, string stamps, string? bad, string cited)
    {
        var dir = NewTempDir();
        try
        {
            var stampsDir = Path.Combine(dir, "carimbos");
            Directory.CreateDirectory(stampsDir);
            var praca = File.ReadAllText(Path.Combine(StampsDir, "teste-praca.tmj"));
            File.WriteAllText(Path.Combine(stampsDir, "teste-praca.tmj"), praca);
            if (bad == "tileset")
            {
                File.WriteAllText(Path.Combine(stampsDir, "teste-ruim.tmj"), praca.Replace("lpc-construcoes.tsj", "provisorio.tsj", StringComparison.Ordinal));
            }
            else if (bad == "espelhado")
            {
                File.WriteAllText(Path.Combine(stampsDir, "teste-ruim.tmj"), praca.Replace("0, 286, 287", "0, 2147483934, 287", StringComparison.Ordinal));
            }

            var config = Path.Combine(dir, $"carimbo-{label}.json");
            File.WriteAllText(config, $$"""
                {
                  "semente": 5,
                  "largura": 48,
                  "altura": 48,
                  "carimbos": {{stamps}},
                  "saidas": [ { "nome": "saida_norte", "x": 20, "y": 0, "largura": 8, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 80, "destino_y": 155 } ],
                  "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 24, "y": 40 } ]
                }
                """);
            var target = Path.Combine(dir, "saida.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target, "--carimbos", stampsDir);

            Assert.True(run.Code == ZoneGenCli.ExitConfig, $"{label}: código {run.Code}, {run.Err}");
            Assert.Contains(cited, run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ tilesets da vila de madeira (issue #202)

    [Fact]
    public void Gerador_conhece_os_sete_tilesets_de_gerador_json_com_firstgid_e_colunas()
    {
        var list = GeneratorTilesets.Load(Root);
        Assert.Equal(
            new[] { "lpc-terreno.tsj", "lpc-construcoes.tsj", "lpc-objetos-diversos.tsj", "lpc-vila-cercas.tsj", "lpc-vila-decoracoes.tsj", "lpc-casas.tsj", "lpc-fazenda.tsj" },
            list.Items.Select(t => t.File));
        Assert.Equal(new[] { 1, 1025, 2049, 3073, 3585, 4609, 5153 }, list.Items.Select(t => t.FirstGid));
        Assert.Equal(new[] { true, true, true, false, false, false, false }, list.Items.Select(t => t.Always));

        var tilesets = ZoneGenCli.LoadTilesets(Root);
        Assert.Equal(7, tilesets.Count);
        Assert.Equal(new[] { 32, 32, 32, 16, 16, 16, 32 }, tilesets.Select(t => t.Columns));
        Assert.Equal(new[] { 32, 32, 32, 16, 16, 16, 32 }, list.Items.Select(t => t.Columns));
    }

    [Theory]
    [InlineData("colunas", "lpc-casas.tsj")]
    [InlineData("tilecount", "lpc-vila-cercas.tsj")]
    public void Tileset_com_colunas_ou_tilecount_fora_do_esperado_e_recusado(string label, string file)
    {
        var dir = NewTempDir();
        try
        {
            var tilesetsDir = Path.Combine(dir, "data", "tilesets");
            Directory.CreateDirectory(tilesetsDir);
            File.Copy(GeneratorTilesets.PathIn(Root), GeneratorTilesets.PathIn(dir));
            foreach (var name in GeneratorTilesets.Load(Root).Items.Select(t => t.File))
            {
                var text = File.ReadAllText(Path.Combine(Root, "data", "tilesets", name));
                if (name == file && label == "colunas")
                {
                    // 8 colunas e imagem mais alta: o leitor aceita, o gerador recusa.
                    text = text.Replace("\"columns\": 16", "\"columns\": 8", StringComparison.Ordinal)
                        .Replace("\"imageheight\": 1088", "\"imageheight\": 2176", StringComparison.Ordinal);
                }
                else if (name == file)
                {
                    // 600 tiles a partir de 3073 invadem o firstgid 3585 das decorações.
                    text = text.Replace("\"tilecount\": 512", "\"tilecount\": 600", StringComparison.Ordinal)
                        .Replace("\"imageheight\": 1024", "\"imageheight\": 4096", StringComparison.Ordinal);
                }

                File.WriteAllText(Path.Combine(tilesetsDir, name), text);
            }

            var ex = Assert.Throws<ConfigException>(() => ZoneGenCli.LoadTilesets(dir));
            Assert.Contains(file, ex.Message, StringComparison.Ordinal);
            Assert.Contains(label == "colunas" ? "colunas" : "tilecount", ex.Message, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Carimbo_com_tilesets_da_vila_cola_os_gids_remapeados_e_lista_os_tilesets_usados()
    {
        var inputs = LoadCase("carimbo-vila.json");
        var zone = Generate(inputs);
        var json = TmjWriter.Write(zone);
        Reread(json, "carimbo-vila");

        // No carimbo: casas firstgid 1, terreno 545, cercas 1569, decorações 2081.
        // Ids locais: grama 181, cercas 5, decorações 100, casas 543 (último tile).
        Assert.Equal(1u + 181, zone.Ground[Index(zone, 10, 20)]);
        Assert.Equal(3073u + 5, zone.Objects[Index(zone, 10, 21)]);
        Assert.Equal(3585u + 100, zone.Objects[Index(zone, 11, 21)]);
        Assert.Equal(4609u + 543, zone.Objects[Index(zone, 12, 21)]);

        using var document = JsonDocument.Parse(json);
        var tilesets = document.RootElement.GetProperty("tilesets");
        Assert.Equal(
            new[]
            {
                (1, "../tilesets/lpc-terreno.tsj"),
                (1025, "../tilesets/lpc-construcoes.tsj"),
                (2049, "../tilesets/lpc-objetos-diversos.tsj"),
                (3073, "../tilesets/lpc-vila-cercas.tsj"),
                (3585, "../tilesets/lpc-vila-decoracoes.tsj"),
                (4609, "../tilesets/lpc-casas.tsj"),
            },
            tilesets.EnumerateArray().Select(t => (t.GetProperty("firstgid").GetInt32(), t.GetProperty("source").GetString()!)));
    }

    [Fact]
    public void Carimbo_so_com_lpc_casas_lista_quatro_tilesets_com_intervalo_de_firstgid()
    {
        var dir = NewTempDir();
        try
        {
            var stampsDir = Path.Combine(dir, "carimbos");
            Directory.CreateDirectory(stampsDir);
            var vila = File.ReadAllText(Path.Combine(StampsDir, "teste-vila.tmj"));
            File.WriteAllText(Path.Combine(stampsDir, "teste-vila.tmj"), vila.Replace("1574, 2181, 544, 0", "0, 0, 544, 0", StringComparison.Ordinal));
            var target = Path.Combine(dir, "saida.tmj");

            var run = RunCli(Root, "teste", "--config", Path.Combine(CasesDir, "carimbo-vila.json"), "--saida", target, "--carimbos", stampsDir);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            var json = File.ReadAllText(target);
            Reread(json, "teste");
            using var document = JsonDocument.Parse(json);
            var tilesets = document.RootElement.GetProperty("tilesets");
            Assert.Equal(new[] { 1, 1025, 2049, 4609 }, tilesets.EnumerateArray().Select(t => t.GetProperty("firstgid").GetInt32()));
            Assert.Equal("../tilesets/lpc-casas.tsj", tilesets[3].GetProperty("source").GetString());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Rascunho_casa_madeira_1_e_colado_pela_linha_de_comando()
    {
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "casa.tmj");
            var stamps = Path.Combine(RepositoryRoot(), "tools", "carimbos");

            var run = RunCli(Root, "teste", "--config", Path.Combine(CasesDir, "carimbo-casa-madeira.json"), "--saida", target, "--carimbos", stamps);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            var json = File.ReadAllText(target);
            Assert.Contains("\"firstgid\": 4609", json, StringComparison.Ordinal);
            Assert.Contains("lpc-casas.tsj", json, StringComparison.Ordinal);
            Reread(json, "teste");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ lista de tilesets em gerador.json (issue #206)

    private static List<(int FirstGid, string Source)> TilesetsOf(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("tilesets").EnumerateArray()
            .Select(t => (t.GetProperty("firstgid").GetInt32(), t.GetProperty("source").GetString()!))
            .ToList();
    }

    private static List<uint> TileLayerGids(string json)
    {
        using var document = JsonDocument.Parse(json);
        var gids = new List<uint>();
        foreach (var layer in document.RootElement.GetProperty("layers").EnumerateArray())
        {
            if (layer.GetProperty("type").GetString() == "tilelayer")
            {
                gids.AddRange(layer.GetProperty("data").EnumerateArray().Select(v => v.GetUInt32()));
            }
        }

        return gids;
    }

    /// <summary>
    /// Raiz temporária com o que o gerador lê de <c>data/</c> (os <c>.tsj</c>,
    /// <c>gerador.json</c> com <paramref name="editList"/> aplicado, blocos,
    /// catálogo de objetos e <c>terreno.json</c>).
    /// </summary>
    private static string NewRootWithList(string dir, Func<string, string> editList)
    {
        var root = Path.Combine(dir, "raiz");
        var tilesetsDir = Path.Combine(root, "data", "tilesets");
        Directory.CreateDirectory(tilesetsDir);
        Directory.CreateDirectory(Path.Combine(root, "data", "geracao"));
        foreach (var name in GeneratorTilesets.Load(Root).Items.Select(t => t.File))
        {
            File.Copy(Path.Combine(Root, "data", "tilesets", name), Path.Combine(tilesetsDir, name));
        }

        foreach (var name in new[] { "lpc-terreno-blocos.json", "lpc-objetos.json" })
        {
            File.Copy(Path.Combine(Root, "data", "tilesets", name), Path.Combine(tilesetsDir, name));
        }

        File.Copy(Path.Combine(Root, "data", "geracao", "terreno.json"), Path.Combine(root, "data", "geracao", "terreno.json"));
        File.WriteAllText(GeneratorTilesets.PathIn(root), editList(File.ReadAllText(GeneratorTilesets.PathIn(Root))));
        return root;
    }

    [Fact]
    public void Carimbo_com_lpc_fazenda_cola_os_gids_remapeados_e_lista_o_tileset()
    {
        var inputs = LoadCase("carimbo-fazenda.json");
        var zone = Generate(inputs);
        var json = TmjWriter.Write(zone);
        Reread(json, "carimbo-fazenda");

        // No carimbo: fazenda firstgid 1, terreno 1665. Ids locais: grama 181, fazenda 40 e 1663.
        Assert.Equal(1u + 181, zone.Ground[Index(zone, 10, 20)]);
        Assert.Equal(5153u + 40, zone.Objects[Index(zone, 10, 21)]);
        Assert.Equal(5153u + 1663, zone.Objects[Index(zone, 11, 21)]);
        Assert.Equal(
            new[]
            {
                (1, "../tilesets/lpc-terreno.tsj"),
                (1025, "../tilesets/lpc-construcoes.tsj"),
                (2049, "../tilesets/lpc-objetos-diversos.tsj"),
                (5153, "../tilesets/lpc-fazenda.tsj"),
            },
            TilesetsOf(json));
    }

    [Fact]
    public void Rascunho_moinho_abandonado_e_colado_pela_linha_de_comando()
    {
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "moinho.tmj");
            var stamps = Path.Combine(RepositoryRoot(), "tools", "carimbos");

            var run = RunCli(Root, "teste", "--config", Path.Combine(CasesDir, "carimbo-moinho.json"), "--saida", target, "--carimbos", stamps);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            var json = File.ReadAllText(target);
            Assert.Contains((5153, "../tilesets/lpc-fazenda.tsj"), TilesetsOf(json));
            Assert.Contains(TileLayerGids(json), g => g >= 5153);
            Reread(json, "teste");
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Tileset_a_mais_em_gerador_json_entra_no_mapa_sem_mudar_codigo()
    {
        var dir = NewTempDir();
        try
        {
            // Cópia do lpc-fazenda com outro nome, no primeiro firstgid livre depois dele (5153 + 1664).
            var root = NewRootWithList(dir, text => text.Replace(
                "{ \"arquivo\": \"lpc-fazenda.tsj\", \"firstgid\": 5153, \"colunas\": 32, \"sempre\": false }",
                "{ \"arquivo\": \"lpc-fazenda.tsj\", \"firstgid\": 5153, \"colunas\": 32, \"sempre\": false },\n    { \"arquivo\": \"fazenda-copia.tsj\", \"firstgid\": 6817, \"colunas\": 32, \"sempre\": false }",
                StringComparison.Ordinal));
            File.Copy(Path.Combine(Root, "data", "tilesets", "lpc-fazenda.tsj"), Path.Combine(root, "data", "tilesets", "fazenda-copia.tsj"));
            var stampsDir = Path.Combine(dir, "carimbos");
            Directory.CreateDirectory(stampsDir);
            var stamp = File.ReadAllText(Path.Combine(StampsDir, "teste-fazenda.tmj"));
            File.WriteAllText(Path.Combine(stampsDir, "teste-fazenda.tmj"), stamp.Replace("lpc-fazenda.tsj", "fazenda-copia.tsj", StringComparison.Ordinal));
            var target = Path.Combine(dir, "saida.tmj");

            var run = RunCli(root, "teste", "--config", Path.Combine(CasesDir, "carimbo-fazenda.json"), "--saida", target, "--carimbos", stampsDir);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            var json = File.ReadAllText(target);
            Assert.Equal(
                new[]
                {
                    (1, "../tilesets/lpc-terreno.tsj"),
                    (1025, "../tilesets/lpc-construcoes.tsj"),
                    (2049, "../tilesets/lpc-objetos-diversos.tsj"),
                    (6817, "../tilesets/fazenda-copia.tsj"),
                },
                TilesetsOf(json));
            Assert.Contains(6817u + 40, TileLayerGids(json));
            Assert.Contains(6817u + 1663, TileLayerGids(json));
            ZoneGenCli.Verify(json, "teste", root);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("firstgid", "\"lpc-vila-decoracoes.tsj\", \"firstgid\": 3585", "\"lpc-vila-decoracoes.tsj\", \"firstgid\": 3000", "'tilesets[4].firstgid'")]
    [InlineData("colunas", "\"lpc-casas.tsj\", \"firstgid\": 4609, \"colunas\": 16", "\"lpc-casas.tsj\", \"firstgid\": 4609, \"colunas\": 8", "'tilesets[5].colunas'")]
    [InlineData("ausente", "\"lpc-fazenda.tsj\"", "\"lpc-celeiro.tsj\"", "'tilesets[6].arquivo'")]
    public void Lista_invalida_em_gerador_json_e_recusada_com_codigo_2(string label, string from, string to, string field)
    {
        var dir = NewTempDir();
        try
        {
            var root = NewRootWithList(dir, text => text.Replace(from, to, StringComparison.Ordinal));
            var target = Path.Combine(dir, "saida.tmj");

            var run = RunCli(root, "teste", "--config", Path.Combine(CasesDir, "carimbo-vila.json"), "--saida", target, "--carimbos", StampsDir);

            Assert.True(run.Code == ZoneGenCli.ExitConfig, $"{label}: código {run.Code}, {run.Err}");
            Assert.Contains(GeneratorTilesets.PathIn(root), run.Err, StringComparison.Ordinal);
            Assert.Contains(field, run.Err, StringComparison.Ordinal);
            if (label == "colunas")
            {
                Assert.Contains("colunas", run.Err, StringComparison.Ordinal);
                Assert.Contains(Path.Combine(root, "data", "tilesets", "lpc-casas.tsj"), run.Err, StringComparison.Ordinal);
            }
            else if (label == "ausente")
            {
                Assert.Contains(Path.Combine(root, "data", "tilesets", "lpc-celeiro.tsj"), run.Err, StringComparison.Ordinal);
            }

            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Gerador_json_ausente_da_codigo_1_citando_o_caminho()
    {
        var dir = NewTempDir();
        try
        {
            var root = NewRootWithList(dir, text => text);
            File.Delete(GeneratorTilesets.PathIn(root));
            var target = Path.Combine(dir, "saida.tmj");

            var run = RunCli(root, "teste", "--config", Path.Combine(CasesDir, "carimbo-vila.json"), "--saida", target, "--carimbos", StampsDir);

            Assert.Equal(ZoneGenCli.ExitIo, run.Code);
            Assert.Contains(GeneratorTilesets.PathIn(root), run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("""{ "tilesets": [] }""", "'tilesets'")]
    [InlineData("""{ "tilesets": [ { "arquivo": "lpc-terreno.tsj", "firstgid": 2, "colunas": 32, "sempre": true } ] }""", "'tilesets[0].firstgid'")]
    [InlineData("""{ "tilesets": [ { "arquivo": "../lpc-terreno.tsj", "firstgid": 1, "colunas": 32, "sempre": true } ] }""", "'tilesets[0].arquivo'")]
    [InlineData("""{ "tilesets": [ { "arquivo": "lpc-terreno.png", "firstgid": 1, "colunas": 32, "sempre": true } ] }""", "'tilesets[0].arquivo'")]
    [InlineData("""{ "tilesets": [ { "arquivo": "a.tsj", "firstgid": 1, "colunas": 32, "sempre": true }, { "arquivo": "a.tsj", "firstgid": 9, "colunas": 32, "sempre": true } ] }""", "'tilesets[1].arquivo'")]
    [InlineData("""{ "tilesets": [ { "arquivo": "a.tsj", "firstgid": 1, "colunas": 0, "sempre": true } ] }""", "'tilesets[0].colunas'")]
    [InlineData("""{ "tilesets": [ { "arquivo": "a.tsj", "firstgid": 1, "colunas": 32, "sempre": "sim" } ] }""", "'tilesets[0].sempre'")]
    [InlineData("""{ "tilesets": [ { "arquivo": "a.tsj", "firstgid": 1, "colunas": 32 } ] }""", "'tilesets[0].sempre'")]
    public void Gerador_json_fora_do_formato_e_recusado_citando_o_campo(string json, string field)
    {
        var ex = Assert.Throws<ConfigException>(() => GeneratorTilesets.Parse(json, "gerador.json"));

        Assert.Contains("gerador.json", ex.Message, StringComparison.Ordinal);
        Assert.Contains(field, ex.Message, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------ zona segura (issue #146)

    private static string SafeConfig(string? safe) => $$"""
        {
          "semente": 5,
          "largura": 48,
          "altura": 48,
          {{(safe is null ? string.Empty : $"\"segura\": {safe},")}}
          "saidas": [ { "nome": "saida_norte", "x": 20, "y": 0, "largura": 8, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 80, "destino_y": 155 } ],
          "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 24, "y": 40 } ]
        }
        """;

    private static List<(string Name, string Type)> MapProperties(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("properties").EnumerateArray()
            .Select(p => (p.GetProperty("name").GetString()!, p.GetProperty("type").GetString()!))
            .ToList();
    }

    [Fact]
    public void Segura_na_configuracao_grava_a_propriedade_entre_provisorio_e_semente()
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "segura.json");
            File.WriteAllText(config, SafeConfig("true"));
            var target = Path.Combine(dir, "segura.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            var json = File.ReadAllText(target);
            Assert.Equal(
                new[] { ("gerador", "string"), ("provisorio", "bool"), ("segura", "bool"), ("semente", "int") },
                MapProperties(json));
            Assert.True(Reread(json, "teste").IsSafe);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public void Sem_segura_a_propriedade_nao_aparece(string? safe)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "sem-segura.json");
            File.WriteAllText(config, SafeConfig(safe));
            var target = Path.Combine(dir, "sem-segura.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            var json = File.ReadAllText(target);
            Assert.Equal(new[] { ("gerador", "string"), ("provisorio", "bool"), ("semente", "int") }, MapProperties(json));
            Assert.DoesNotContain("\"segura\"", json, StringComparison.Ordinal);
            Assert.False(Reread(json, "teste").IsSafe);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("\"sim\"")]
    [InlineData("1")]
    public void Segura_com_tipo_errado_e_recusada_com_codigo_2(string safe)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "segura-errada.json");
            File.WriteAllText(config, SafeConfig(safe));
            var target = Path.Combine(dir, "segura-errada.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target);

            Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
            Assert.Contains(config, run.Err, StringComparison.Ordinal);
            Assert.Contains("'segura'", run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ Vila de Tharn (issue #146)

    [Fact]
    public void Vila_de_Tharn_feita_a_mao_nao_e_sobrescrita_pelo_gerador()
    {
        // Desde a #224 a Vila é composta à mão (marca 'ajustada_a_mao'): o
        // gerador recusa sobrescrevê-la e não mexe no arquivo.
        var repo = RepositoryRoot();
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "vila-de-tharn.tmj");
            var versioned = File.ReadAllBytes(Path.Combine(repo, "data", "zones", "vila-de-tharn.tmj"));
            File.WriteAllBytes(target, versioned);

            var run = RunCli(
                repo,
                "vila-de-tharn",
                "--config",
                Path.Combine(repo, "data", "geracao", "zonas", "vila-de-tharn.json"),
                "--carimbos",
                Path.Combine(repo, "tools", "carimbos"),
                "--saida",
                target);

            Assert.Equal(ZoneGenCli.ExitAdjusted, run.Code);
            Assert.Equal(versioned, File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Vila_de_Tharn_nao_tem_janela_so_de_grama_lisa()
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(
            repo,
            Path.Combine(repo, "data", "geracao", "zonas", "vila-de-tharn.json"),
            Path.Combine(repo, "tools", "carimbos"));
        var zone = TerrainGenerator.Generate(inputs);

        var failing = Density.FailingWindows(zone, inputs.Blocks);

        Assert.True(failing.Count == 0, $"{failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
    }

    // ------------------------------------------------------------ carimbo sobre a água (issue #148)

    private const int OverWaterX = 21;
    private const int OverWaterY = 20;

    /// <summary>
    /// Zona de 48×48 com um rio de 10 tiles de norte a sul na coluna 24 e o
    /// carimbo <c>teste-praca</c> (6×6) colado no meio dele, com ou sem
    /// <c>sobreAgua</c> (<paramref name="overWater"/> é o texto JSON do valor).
    /// </summary>
    private static string OverWaterConfig(string? overWater) => $$"""
        {
          "semente": 7,
          "largura": 48,
          "altura": 48,
          "rios": [ { "tipo": "rio", "pontos": [[24, -4], [24, 52]], "larguraMin": 10, "larguraMax": 10 } ],
          "saidas": [ { "nome": "saida_norte", "x": 4, "y": 0, "largura": 8, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 63, "destino_y": 91 } ],
          "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 8, "y": 40 } ],
          "carimbos": [ { "arquivo": "teste-praca", "x": {{OverWaterX}}, "y": {{OverWaterY}}{{(overWater is null ? string.Empty : $", \"sobreAgua\": {overWater}")}} } ]
        }
        """;

    private static GeneratedZone GenerateOverWater(string? overWater)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "sobre-agua.json");
            File.WriteAllText(config, OverWaterConfig(overWater));
            return TerrainGenerator.Generate(ZoneGenCli.Load(Root, config, StampsDir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>Anel de 1 tile em volta do carimbo, só nas fileiras de cima e de baixo (as colunas do rio).</summary>
    private static List<(int X, int Y)> OverWaterRing()
    {
        var cells = new List<(int X, int Y)>();
        for (var x = OverWaterX; x < OverWaterX + 6; x++)
        {
            cells.Add((x, OverWaterY - 1));
            cells.Add((x, OverWaterY + 6));
        }

        return cells;
    }

    [Fact]
    public void SobreAgua_mantem_a_agua_no_anel_do_carimbo_sem_areia_nem_caminho()
    {
        var zone = GenerateOverWater("true");

        Assert.All(OverWaterRing(), c => Assert.True(zone.Water[c.X, c.Y], $"Tile ({c.X}, {c.Y}) do anel sem água."));
        for (var y = OverWaterY - 1; y <= OverWaterY + 6; y++)
        {
            for (var x = OverWaterX - 1; x <= OverWaterX + 6; x++)
            {
                Assert.False(zone.Sand[x, y], $"Tile ({x}, {y}) da reserva com areia.");
                Assert.False(zone.PathMask[x, y], $"Tile ({x}, {y}) da reserva com caminho.");
            }
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public void Sem_sobreAgua_o_anel_do_carimbo_fica_sem_agua(string? overWater)
    {
        var zone = GenerateOverWater(overWater);

        Assert.All(OverWaterRing(), c => Assert.False(zone.Water[c.X, c.Y], $"Tile ({c.X}, {c.Y}) do anel com água."));
    }

    [Theory]
    [InlineData("\"sim\"")]
    [InlineData("1")]
    public void SobreAgua_com_tipo_errado_e_recusado_com_codigo_2(string overWater)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "sobre-agua-errado.json");
            File.WriteAllText(config, OverWaterConfig(overWater));
            var target = Path.Combine(dir, "sobre-agua-errado.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target, "--carimbos", StampsDir);

            Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
            Assert.Contains(config, run.Err, StringComparison.Ordinal);
            Assert.Contains("'carimbos[0].sobreAgua'", run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ carimbo sobre o platô (issue #149)

    private const int OnPlateauX = 21;
    private const int OnPlateauY = 20;

    /// <summary>
    /// Zona de 48×48 com um platô retangular de 28×28 (x e y de 10 a 37, rampas
    /// ao sul e a oeste) e o carimbo <c>teste-praca</c> (6×6) colado em
    /// (<paramref name="x"/>, <paramref name="y"/>), com ou sem
    /// <c>sobrePlato</c> (<paramref name="onPlateau"/> é o texto JSON do valor).
    /// </summary>
    private static string OnPlateauConfig(string? onPlateau, int x = OnPlateauX, int y = OnPlateauY) => $$"""
        {
          "semente": 11,
          "largura": 48,
          "altura": 48,
          "platos": [ { "retangulo": { "x": 10, "y": 10, "largura": 28, "altura": 28 }, "rampas": [ { "lado": "sul", "posicao": 24 }, { "lado": "oeste", "posicao": 24 } ] } ],
          "saidas": [ { "nome": "saida_norte", "x": 4, "y": 0, "largura": 8, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 63, "destino_y": 91 } ],
          "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 4, "y": 44 } ],
          "carimbos": [ { "arquivo": "teste-praca", "x": {{x}}, "y": {{y}}{{(onPlateau is null ? string.Empty : $", \"sobrePlato\": {onPlateau}")}} } ]
        }
        """;

    private static GeneratedZone GenerateOnPlateau(string? onPlateau)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "sobre-plato.json");
            File.WriteAllText(config, OnPlateauConfig(onPlateau));
            return TerrainGenerator.Generate(ZoneGenCli.Load(Root, config, StampsDir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>Anel de 1 tile em volta do retângulo 6×6 do carimbo, a <paramref name="distance"/> tiles dele.</summary>
    private static List<(int X, int Y)> OnPlateauRing(int distance = 1)
    {
        var cells = new List<(int X, int Y)>();
        for (var y = OnPlateauY - distance; y <= OnPlateauY + 5 + distance; y++)
        {
            for (var x = OnPlateauX - distance; x <= OnPlateauX + 5 + distance; x++)
            {
                if (Math.Max(Math.Max(OnPlateauX - x, x - (OnPlateauX + 5)), Math.Max(OnPlateauY - y, y - (OnPlateauY + 5))) == distance)
                {
                    cells.Add((x, y));
                }
            }
        }

        return cells;
    }

    [Fact]
    public void SobrePlato_deixa_o_carimbo_no_topo_sem_borda_em_volta_e_alcancavel()
    {
        var zone = GenerateOnPlateau("true");

        // A reserva (retângulo mais 1 tile) é toda topo de platô, sem colisão no anel.
        for (var y = OnPlateauY - 1; y <= OnPlateauY + 6; y++)
        {
            for (var x = OnPlateauX - 1; x <= OnPlateauX + 6; x++)
            {
                Assert.True(zone.Plateau[x, y], $"Tile ({x}, {y}) da reserva fora do platô.");
                Assert.False(zone.PlateauRing[x, y], $"Tile ({x}, {y}) da reserva na borda do platô.");
            }
        }

        Assert.All(OnPlateauRing(), c => Assert.Equal(0u, zone.Collision[Index(zone, c.X, c.Y)]));
        Assert.All(OnPlateauRing(2), c => Assert.False(zone.PlateauRing[c.X, c.Y], $"Tile ({c.X}, {c.Y}) a 2 tiles do carimbo na borda."));

        // O anel em volta do carimbo é alcançável da entrada (grade relida, 4 direções).
        var map = Reread(TmjWriter.Write(zone));
        var seen = new bool[map.Grid.Height, map.Grid.Width];
        var queue = new Queue<(int X, int Y)>();
        seen[44, 4] = true;
        queue.Enqueue((4, 44));
        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
            {
                if (nx >= 0 && ny >= 0 && nx < map.Grid.Width && ny < map.Grid.Height && !seen[ny, nx] && !map.Grid.IsBlocked(nx, ny))
                {
                    seen[ny, nx] = true;
                    queue.Enqueue((nx, ny));
                }
            }
        }

        Assert.Contains(OnPlateauRing(), c => seen[c.Y, c.X]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("false")]
    public void Sem_sobrePlato_o_carimbo_abre_um_buraco_com_borda_no_plato(string? onPlateau)
    {
        var zone = GenerateOnPlateau(onPlateau);

        // A reserva sai do platô, e a borda nasce logo depois dela.
        Assert.All(OnPlateauRing(), c => Assert.False(zone.Plateau[c.X, c.Y], $"Tile ({c.X}, {c.Y}) da reserva no platô."));
        Assert.Contains(OnPlateauRing(2), c => zone.PlateauRing[c.X, c.Y] && zone.Collision[Index(zone, c.X, c.Y)] != 0);
    }

    [Fact]
    public void SobrePlato_encostado_na_borda_e_recusado_com_codigo_2_citando_o_carimbo()
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "sobre-plato-borda.json");
            File.WriteAllText(config, OnPlateauConfig("true", x: 8, y: 20));
            var target = Path.Combine(dir, "sobre-plato-borda.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target, "--carimbos", StampsDir);

            Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
            Assert.Contains("o carimbo 'teste-praca' com sobrePlato precisa ficar inteiro no topo de um platô, longe da borda", run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("\"sim\"")]
    [InlineData("1")]
    public void SobrePlato_com_tipo_errado_e_recusado_com_codigo_2(string onPlateau)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "sobre-plato-errado.json");
            File.WriteAllText(config, OnPlateauConfig(onPlateau));
            var target = Path.Combine(dir, "sobre-plato-errado.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target, "--carimbos", StampsDir);

            Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
            Assert.Contains(config, run.Err, StringComparison.Ordinal);
            Assert.Contains("'carimbos[0].sobrePlato'", run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ Colinas do Vigia (issue #149)

    [Fact]
    public void Colinas_do_Vigia_regeradas_dao_exatamente_os_bytes_versionados()
    {
        var repo = RepositoryRoot();
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "colinas-do-vigia.tmj");

            var run = RunCli(
                repo,
                "colinas-do-vigia",
                "--config",
                Path.Combine(repo, "data", "geracao", "zonas", "colinas-do-vigia.json"),
                "--carimbos",
                Path.Combine(repo, "tools", "carimbos"),
                "--saida",
                target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            Assert.Equal(File.ReadAllBytes(Path.Combine(repo, "data", "zones", "colinas-do-vigia.tmj")), File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Colinas_do_Vigia_nao_tem_janela_so_de_grama_lisa()
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(
            repo,
            Path.Combine(repo, "data", "geracao", "zonas", "colinas-do-vigia.json"),
            Path.Combine(repo, "tools", "carimbos"));
        var zone = TerrainGenerator.Generate(inputs);

        var failing = Density.FailingWindows(zone, inputs.Blocks);

        Assert.True(failing.Count == 0, $"{failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
    }

    // ------------------------------------------------------------ Vau do Tharn (issue #148)

    [Fact]
    public void Vau_do_Tharn_regerado_da_exatamente_os_bytes_versionados()
    {
        var repo = RepositoryRoot();
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "vau-do-tharn.tmj");

            var run = RunCli(
                repo,
                "vau-do-tharn",
                "--config",
                Path.Combine(repo, "data", "geracao", "zonas", "vau-do-tharn.json"),
                "--carimbos",
                Path.Combine(repo, "tools", "carimbos"),
                "--saida",
                target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            Assert.Equal(File.ReadAllBytes(Path.Combine(repo, "data", "zones", "vau-do-tharn.tmj")), File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Vau_do_Tharn_nao_tem_janela_so_de_grama_lisa()
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(
            repo,
            Path.Combine(repo, "data", "geracao", "zonas", "vau-do-tharn.json"),
            Path.Combine(repo, "tools", "carimbos"));
        var zone = TerrainGenerator.Generate(inputs);

        var failing = Density.FailingWindows(zone, inputs.Blocks);

        Assert.True(failing.Count == 0, $"{failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
    }

    // ------------------------------------------------------------ luz ambiente (issue #151)

    /// <summary>
    /// Zona de 48×48 sem água nem carimbo, com ou sem <c>luzAmbiente</c>
    /// (<paramref name="ambient"/> é o texto JSON do valor).
    /// </summary>
    private static string AmbientConfig(string? ambient) => $$"""
        {
          "semente": 7,
          "largura": 48,
          "altura": 48,
          {{(ambient is null ? string.Empty : $"\"luzAmbiente\": {ambient},")}}
          "saidas": [ { "nome": "saida_norte", "x": 4, "y": 0, "largura": 8, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 63, "destino_y": 91 } ],
          "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 8, "y": 40 } ]
        }
        """;

    private static string GenerateAmbient(string? ambient)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "luz-ambiente.json");
            File.WriteAllText(config, AmbientConfig(ambient));
            return TmjWriter.Write(TerrainGenerator.Generate(ZoneGenCli.Load(Root, config, StampsDir)));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("#ff5a6478", 0x5A, 0x64, 0x78)]
    [InlineData("#203040", 0x20, 0x30, 0x40)]
    public void LuzAmbiente_grava_a_propriedade_de_cor_entre_gerador_e_provisorio(string color, int r, int g, int b)
    {
        var json = GenerateAmbient($"\"{color}\"");
        using var document = JsonDocument.Parse(json);
        var properties = document.RootElement.GetProperty("properties").EnumerateArray().ToArray();

        Assert.Equal(
            new[] { "gerador", "luz_ambiente", "provisorio", "semente" },
            properties.Select(p => p.GetProperty("name").GetString()).ToArray());
        Assert.Equal("color", properties[1].GetProperty("type").GetString());
        Assert.Equal(color, properties[1].GetProperty("value").GetString());

        var map = Reread(json);
        Assert.Equal((ZoneColor?)new ZoneColor((byte)r, (byte)g, (byte)b), map.AmbientLight);
    }

    [Fact]
    public void Sem_luzAmbiente_a_propriedade_nao_aparece()
    {
        var json = GenerateAmbient(null);

        Assert.DoesNotContain("luz_ambiente", json, StringComparison.Ordinal);
        Assert.Null(Reread(json).AmbientLight);
    }

    [Theory]
    [InlineData("\"azul\"")]
    [InlineData("\"#12345\"")]
    [InlineData("\"#gg0000\"")]
    [InlineData("5")]
    [InlineData("true")]
    public void LuzAmbiente_fora_do_formato_ou_com_tipo_errado_e_recusada_com_codigo_2(string ambient)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "luz-ambiente-errada.json");
            File.WriteAllText(config, AmbientConfig(ambient));
            var target = Path.Combine(dir, "luz-ambiente-errada.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target, "--carimbos", StampsDir);

            Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
            Assert.Contains(config, run.Err, StringComparison.Ordinal);
            Assert.Contains("'luzAmbiente'", run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ Orla da Mata (issue #151)

    [Fact]
    public void Orla_da_Mata_regerada_da_exatamente_os_bytes_versionados()
    {
        var repo = RepositoryRoot();
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "orla-da-mata.tmj");

            var run = RunCli(
                repo,
                "orla-da-mata",
                "--config",
                Path.Combine(repo, "data", "geracao", "zonas", "orla-da-mata.json"),
                "--carimbos",
                Path.Combine(repo, "tools", "carimbos"),
                "--saida",
                target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            Assert.Equal(File.ReadAllBytes(Path.Combine(repo, "data", "zones", "orla-da-mata.tmj")), File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Orla_da_Mata_nao_tem_janela_so_de_grama_lisa()
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(
            repo,
            Path.Combine(repo, "data", "geracao", "zonas", "orla-da-mata.json"),
            Path.Combine(repo, "tools", "carimbos"));
        var zone = TerrainGenerator.Generate(inputs);

        var failing = Density.FailingWindows(zone, inputs.Blocks);

        Assert.True(failing.Count == 0, $"{failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
    }

    // ------------------------------------------------------------ Pastos do Moinho (issue #147)

    [Fact]
    public void Pastos_do_Moinho_regerados_dao_exatamente_os_bytes_versionados()
    {
        var repo = RepositoryRoot();
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "pastos-do-moinho.tmj");

            var run = RunCli(
                repo,
                "pastos-do-moinho",
                "--config",
                Path.Combine(repo, "data", "geracao", "zonas", "pastos-do-moinho.json"),
                "--carimbos",
                Path.Combine(repo, "tools", "carimbos"),
                "--saida",
                target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            Assert.DoesNotContain("Aviso: cruzamento de água", run.Out, StringComparison.Ordinal);
            Assert.Equal(File.ReadAllBytes(Path.Combine(repo, "data", "zones", "pastos-do-moinho.tmj")), File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Pastos_do_Moinho_nao_tem_janela_so_de_grama_lisa()
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(
            repo,
            Path.Combine(repo, "data", "geracao", "zonas", "pastos-do-moinho.json"),
            Path.Combine(repo, "tools", "carimbos"));
        var zone = TerrainGenerator.Generate(inputs);

        var failing = Density.FailingWindows(zone, inputs.Blocks);

        Assert.True(failing.Count == 0, $"{failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
    }

    // ------------------------------------------------------------ Granjas Queimadas (issue #150)

    [Fact]
    public void Granjas_Queimadas_regeradas_dao_exatamente_os_bytes_versionados()
    {
        var repo = RepositoryRoot();
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, "granjas-queimadas.tmj");

            var run = RunCli(
                repo,
                "granjas-queimadas",
                "--config",
                Path.Combine(repo, "data", "geracao", "zonas", "granjas-queimadas.json"),
                "--carimbos",
                Path.Combine(repo, "tools", "carimbos"),
                "--saida",
                target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            Assert.Equal(File.ReadAllBytes(Path.Combine(repo, "data", "zones", "granjas-queimadas.tmj")), File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Granjas_Queimadas_nao_tem_janela_so_de_grama_lisa()
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(
            repo,
            Path.Combine(repo, "data", "geracao", "zonas", "granjas-queimadas.json"),
            Path.Combine(repo, "tools", "carimbos"));
        var zone = TerrainGenerator.Generate(inputs);

        var failing = Density.FailingWindows(zone, inputs.Blocks);

        Assert.True(failing.Count == 0, $"{failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
    }

    // ------------------------------------------------------------ Pontos de caça (issue #239)

    [Theory]
    [InlineData("pedreira-velha")]
    [InlineData("guarnicao-caida")]
    public void Ponto_de_caca_regerado_da_exatamente_os_bytes_versionados(string id)
    {
        var repo = RepositoryRoot();
        var dir = NewTempDir();
        try
        {
            var target = Path.Combine(dir, id + ".tmj");

            var run = RunCli(
                repo,
                id,
                "--config",
                Path.Combine(repo, "data", "geracao", "zonas", id + ".json"),
                "--carimbos",
                Path.Combine(repo, "tools", "carimbos"),
                "--saida",
                target);

            Assert.True(run.Code == ZoneGenCli.ExitOk, run.Err);
            Assert.Equal(File.ReadAllBytes(Path.Combine(repo, "data", "zones", id + ".tmj")), File.ReadAllBytes(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData("pedreira-velha")]
    [InlineData("guarnicao-caida")]
    public void Ponto_de_caca_nao_tem_janela_so_de_grama_lisa(string id)
    {
        var repo = RepositoryRoot();
        var inputs = ZoneGenCli.Load(
            repo,
            Path.Combine(repo, "data", "geracao", "zonas", id + ".json"),
            Path.Combine(repo, "tools", "carimbos"));
        var zone = TerrainGenerator.Generate(inputs);

        var failing = Density.FailingWindows(zone, inputs.Blocks);

        Assert.True(failing.Count == 0, $"{failing.Count} janela(s) só de grama lisa, a primeira em {failing.FirstOrDefault()}");
    }

    /// <summary>
    /// Zona de 48×48 sem água nem carimbo, com ou sem <c>bonusGrupo</c>
    /// (<paramref name="bonus"/> é o texto JSON do valor).
    /// </summary>
    private static string BonusConfig(string? bonus) => $$"""
        {
          "semente": 11,
          "largura": 48,
          "altura": 48,
          {{(bonus is null ? string.Empty : $"\"bonusGrupo\": {bonus},")}}
          "saidas": [ { "nome": "saida_norte", "x": 20, "y": 0, "largura": 8, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 80, "destino_y": 155 } ],
          "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 24, "y": 40 } ]
        }
        """;

    private static (int Code, string Err, string? Json) GenerateBonus(string? bonus)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "bonus.json");
            File.WriteAllText(config, BonusConfig(bonus));
            var target = Path.Combine(dir, "bonus.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target);

            return (run.Code, run.Err.Replace(config, "<config>", StringComparison.Ordinal), File.Exists(target) ? File.ReadAllText(target) : null);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void BonusGrupo_grava_as_duas_propriedades_int_antes_de_gerador()
    {
        var (code, err, json) = GenerateBonus("""{ "experiencia": 30, "loot": 50 }""");

        Assert.True(code == ZoneGenCli.ExitOk, err);
        Assert.Equal(
            new[] { ("bonus_grupo_loot", "int"), ("bonus_grupo_xp", "int"), ("gerador", "string"), ("provisorio", "bool"), ("semente", "int") },
            MapProperties(json!));
        Assert.Equal(new ZonePartyBonus(30, 50), Reread(json!, "teste").PartyBonus);
    }

    [Fact]
    public void Sem_bonusGrupo_as_propriedades_nao_aparecem_e_o_resto_do_mapa_e_igual()
    {
        var (code, err, without) = GenerateBonus(null);
        var (codeWith, errWith, with) = GenerateBonus("""{ "experiencia": 0, "loot": 0 }""");

        Assert.True(code == ZoneGenCli.ExitOk, err);
        Assert.True(codeWith == ZoneGenCli.ExitOk, errWith);
        Assert.DoesNotContain("bonus_grupo", without!, StringComparison.Ordinal);
        Assert.Equal(new[] { ("gerador", "string"), ("provisorio", "bool"), ("semente", "int") }, MapProperties(without!));
        Assert.Equal(default, Reread(without!, "teste").PartyBonus);

        using var a = JsonDocument.Parse(without!);
        using var b = JsonDocument.Parse(with!);
        Assert.Equal(a.RootElement.GetProperty("layers").GetRawText(), b.RootElement.GetProperty("layers").GetRawText());
        Assert.Equal(a.RootElement.GetProperty("tilesets").GetRawText(), b.RootElement.GetProperty("tilesets").GetRawText());
    }

    [Theory]
    [InlineData("""{ "experiencia": "30", "loot": 50 }""", "'bonusGrupo.experiencia'")]
    [InlineData("""{ "experiencia": 1.5, "loot": 50 }""", "'bonusGrupo.experiencia'")]
    [InlineData("""{ "experiencia": -1, "loot": 50 }""", "'bonusGrupo.experiencia'")]
    [InlineData("""{ "experiencia": 30, "loot": 501 }""", "'bonusGrupo.loot'")]
    [InlineData("""{ "experiencia": 30, "loot": true }""", "'bonusGrupo.loot'")]
    [InlineData("""{ "experiencia": 30 }""", "'bonusGrupo.loot'")]
    [InlineData("30", "'bonusGrupo'")]
    public void BonusGrupo_fora_da_faixa_ou_com_tipo_errado_e_recusado_com_codigo_2(string bonus, string field)
    {
        var (code, err, json) = GenerateBonus(bonus);

        Assert.Equal(ZoneGenCli.ExitConfig, code);
        Assert.Contains("<config>", err, StringComparison.Ordinal);
        Assert.Contains(field, err, StringComparison.Ordinal);
        Assert.Null(json);
    }

    /// <summary>Raiz do repositório: a primeira pasta acima da saída dos testes com <c>tools/carimbos</c>.</summary>
    private static string RepositoryRoot()
    {
        var dir = new DirectoryInfo(Root);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "tools", "carimbos")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException($"Nenhuma pasta acima de '{Root}' tem 'tools/carimbos'.");
    }

    // ------------------------------------------------------------ colisão dos objetos

    [Fact]
    public void Colisao_dos_objetos_sai_do_colide_e_a_camada_colisao_so_tem_a_borda_dos_platos()
    {
        var inputs = LoadCase("exemplo.json");
        var zone = Generate(inputs);
        var map = Reread(TmjWriter.Write(zone));

        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                var edge = zone.PlateauRing[x, y] && !zone.Ramps[x, y];
                Assert.Equal(edge, zone.Collision[Index(zone, x, y)] != 0);
            }
        }

        Assert.NotEmpty(zone.PlacedObjects);
        foreach (var placed in zone.PlacedObjects)
        {
            foreach (var cell in inputs.Objects.Find(placed.Name)!.Cells.Where(c => c.IsBase))
            {
                Assert.True(map.Grid.IsBlocked(placed.X + cell.Dx, placed.Y + cell.Dy), $"base de '{placed.Name}' livre em ({placed.X + cell.Dx}, {placed.Y + cell.Dy})");
            }
        }
    }

    [Fact]
    public void Toda_celula_da_base_dos_objetos_utilizaveis_tem_colide()
    {
        var inputs = LoadCase("exemplo.json");
        var withBase = inputs.Objects.Objects.Where(o => o.Usable && o.HasBase).ToList();

        Assert.True(withBase.Count >= 9, $"objetos utilizáveis com base: {withBase.Count}");
        Assert.Empty(inputs.Objects.MissingCollides(inputs.Tilesets));
    }

    [Fact]
    public void Celulas_dos_objetos_seguem_a_regra_da_base_e_do_acima()
    {
        var objects = LoadCase("exemplo.json").Objects;
        var oak = objects.Find("carvalho")!;
        Assert.Equal(12, oak.Cells.Count);
        Assert.Equal(new[] { 1022 }, oak.Cells.Where(c => c.IsBase).Select(c => c.LocalId));
        Assert.Equal(6, oak.Cells.Count(c => c.Above));
        Assert.Equal((1, 3), (oak.Anchor.Dx, oak.Anchor.Dy));

        var small = objects.Find("arvore_pequena")!;
        Assert.Equal(new[] { 1019, 1020 }, small.Cells.Where(c => c.IsBase).Select(c => c.LocalId));

        var torch = objects.Find("tocha")!;
        Assert.Equal(new[] { 765 }, torch.Cells.Where(c => c.IsBase).Select(c => c.LocalId));
        Assert.Equal(1025u + 765, torch.Cells.Single(c => c.IsBase).Gid);

        Assert.False(objects.Find("parede_tijolo")!.OnGrid);
        Assert.False(objects.Find("porta_madeira")!.OnGrid);
    }

    // ------------------------------------------------------------ acabamento (issue #225)

    private const string FinishingCase = "acabamento-carimbo.json";

    public static IEnumerable<object[]> RealZones() =>
        new[] { "pastos-do-moinho", "vau-do-tharn", "colinas-do-vigia", "granjas-queimadas", "orla-da-mata", "pedreira-velha", "guarnicao-caida" }
            .Select(z => new object[] { z });

    private static ZoneGenInputs LoadRealZone(string id)
    {
        var repo = RepositoryRoot();
        return ZoneGenCli.Load(repo, Path.Combine(repo, "data", "geracao", "zonas", id + ".json"), Path.Combine(repo, "tools", "carimbos"));
    }

    /// <summary>Água no <c>chao</c>: tiles de algum bloco <c>agua*</c> do <c>lpc-terreno</c>.</summary>
    private static Mask GroundWater(ZoneGenInputs inputs, GeneratedZone zone)
    {
        var tiles = inputs.Blocks.Blocks.Where(b => b.Name.StartsWith("agua", StringComparison.Ordinal)).SelectMany(TilesOf).ToHashSet();
        var mask = new Mask(zone.Width, zone.Height);
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                var gid = zone.Ground[Index(zone, x, y)];
                mask[x, y] = gid != 0 && gid <= 1024 && tiles.Contains((int)gid - 1);
            }
        }

        return mask;
    }

    /// <summary>Máscara das células do <c>chao_2</c> com tile do bloco.</summary>
    private static Mask LayerMask(GeneratedZone zone, uint[] layer, TerrainBlock block)
    {
        var tiles = TilesOf(block);
        var mask = new Mask(zone.Width, zone.Height);
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                var gid = layer[Index(zone, x, y)];
                mask[x, y] = gid != 0 && gid <= 1024 && tiles.Contains((int)gid - 1);
            }
        }

        return mask;
    }

    private static StampArea AreaOf((string Name, int X, int Y, int Width, int Height) a) => new(a.Name, a.X, a.Y, a.Width, a.Height, false);

    [Fact]
    public void Acabamento_mesma_semente_gera_os_mesmos_bytes_e_passa_na_releitura()
    {
        var first = TmjWriter.Write(Generate(LoadCase(FinishingCase)));
        var second = TmjWriter.Write(Generate(LoadCase(FinishingCase)));

        Assert.Equal(Encoding.UTF8.GetBytes(first), Encoding.UTF8.GetBytes(second));
        AssertReachable(Reread(first, "acabamento-carimbo"), 225);
    }

    [Fact]
    public void Acabamento_pisos_de_material_dos_carimbos_tem_a_peca_do_papel_e_a_faixa_fina_tem_grama_por_cima()
    {
        var inputs = LoadCase(FinishingCase);
        var zone = Generate(inputs);
        var grass = TilesOf(inputs.Blocks.Find("grama")!);
        var thin = 0;
        foreach (var name in zone.Finishing.MaterialBlocks)
        {
            var block = inputs.Blocks.Find(name)!;
            var mask = LayerMask(zone, zone.Ground2, block);
            var centers = block.Variations.Append(block.Roles[TileRole.Center]).ToHashSet();
            foreach (var area in zone.StampAreas)
            {
                for (var y = area.Y - 1; y <= area.Y + area.Height; y++)
                {
                    for (var x = area.X - 1; x <= area.X + area.Width; x++)
                    {
                        if (!mask[x, y])
                        {
                            continue;
                        }

                        var tile = (int)zone.Ground2[Index(zone, x, y)] - 1;
                        var role = Transitions.RoleOf(mask, x, y);
                        var where = $"bloco '{name}', tile ({x}, {y})";
                        if (role == TileRole.Center)
                        {
                            Assert.True(centers.Contains(tile), $"miolo com tile {tile}: {where}");
                            continue;
                        }

                        if (role != TileRole.None)
                        {
                            Assert.True(block.Roles[role] == tile, $"papel {role} com tile {tile}: {where}");
                            continue;
                        }

                        // Faixa de 1 tile: miolo, e a grama recorta por cima nas vizinhas do lado aberto.
                        thin++;
                        Assert.True(centers.Contains(tile), $"faixa fina sem miolo: {where}");
                        foreach (var (dx, dy) in new[] { (0, -1), (0, 1), (-1, 0), (1, 0) })
                        {
                            if (mask[x + dx, y + dy])
                            {
                                continue;
                            }

                            var i = Index(zone, x + dx, y + dy);
                            Assert.Equal((uint)block.Roles[TileRole.Center] + 1, zone.Ground[i]);
                            Assert.True(grass.Contains((int)zone.Ground2[i] - 1), $"sem grama por cima ao lado da faixa: {where}, vizinha ({x + dx}, {y + dy})");
                        }
                    }
                }
            }
        }

        // O carimbo de teste tem uma faixa de 4 tiles; ele foi colado duas vezes.
        Assert.Equal(8, thin);
    }

    [Fact]
    public void Acabamento_grama_vizinha_de_piso_duro_recebe_o_piso_por_baixo_e_a_grama_por_cima()
    {
        var inputs = LoadCase(FinishingCase);
        var zone = Generate(inputs);
        var deck = new HashSet<int> { 657, 658 };
        var grass = TilesOf(inputs.Blocks.Find("grama")!);
        bool IsDeck(int x, int y) => deck.Contains((int)zone.Ground2[Index(zone, x, y)] - 1);
        var checkedCells = 0;
        for (var y = 1; y < zone.Height - 1; y++)
        {
            for (var x = 1; x < zone.Width - 1; x++)
            {
                if (IsDeck(x, y))
                {
                    continue;
                }

                var nearDeck = false;
                for (var dy = -1; dy <= 1 && !nearDeck; dy++)
                {
                    for (var dx = -1; dx <= 1 && !nearDeck; dx++)
                    {
                        nearDeck = IsDeck(x + dx, y + dy);
                    }
                }

                if (!nearDeck)
                {
                    continue;
                }

                checkedCells++;
                var i = Index(zone, x, y);
                Assert.True(deck.Contains((int)zone.Ground[i] - 1), $"sem deque por baixo em ({x}, {y})");
                Assert.True(grass.Contains((int)zone.Ground2[i] - 1), $"sem grama por cima em ({x}, {y})");
            }
        }

        // Deque 3×3 no canto do carimbo: 16 vizinhas, em cada uma das duas colagens.
        Assert.Equal(32, checkedCells);
    }

    [Fact]
    public void Acabamento_agua_do_carimbo_sobreAgua_usa_os_papeis_da_agua_na_grama_e_continua_bloqueada()
    {
        var inputs = LoadCase(FinishingCase);
        var zone = Generate(inputs);
        var map = Reread(TmjWriter.Write(zone), "acabamento-carimbo");
        var water = inputs.Blocks.Find("agua_na_grama")!;
        var placement = inputs.Zone.Stamps.Single(s => s.OverWater);
        var mask = GroundWater(inputs, zone);
        var cells = 0;
        for (var y = placement.Y + 5; y <= placement.Y + 7; y++)
        {
            for (var x = placement.X + 5; x <= placement.X + 9; x++)
            {
                cells++;
                var role = Transitions.RoleOf(mask, x, y);
                Assert.NotEqual(TileRole.None, role);
                Assert.Equal((uint)water.Roles[role] + 1, zone.Ground[Index(zone, x, y)]);
                Assert.True(map.Grid.IsBlocked(x, y), $"água livre em ({x}, {y})");
            }
        }

        Assert.Equal(15, cells);

        // Vau do Tharn: a água continua por baixo do tabuleiro da ponte, então
        // a faixa de 1 tile de água entre o tabuleiro e a grama ganha a borda
        // do lado da grama em vez do miolo.
        var vauInputs = LoadRealZone("vau-do-tharn");
        var vau = TerrainGenerator.Generate(vauInputs);
        var bridge = vau.StampAreas.Single(a => a.Name == "ponte-quebrada");
        var deckTiles = vau.Finishing.HardFloors.SelectMany(f => f.Tiles).SelectMany(r => r).ToHashSet();
        var vauWater = GroundWater(vauInputs, vau);
        var vauMask = vauWater.Clone();
        for (var y = bridge.Y; y < bridge.Y + bridge.Height; y++)
        {
            for (var x = bridge.X; x < bridge.X + bridge.Width; x++)
            {
                var i = Index(vau, x, y);
                var gid = vau.Ground2[i] != 0 ? vau.Ground2[i] : vau.Ground[i];
                if (gid != 0 && gid <= 1024 && deckTiles.Contains((int)gid - 1))
                {
                    vauMask[x, y] = true;
                }
            }
        }

        var strip = 0;
        for (var y = bridge.Y - 2; y <= bridge.Y + bridge.Height + 1; y++)
        {
            for (var x = bridge.X - 2; x <= bridge.X + bridge.Width + 1; x++)
            {
                if (!vauWater[x, y])
                {
                    continue;
                }

                var role = Transitions.RoleOf(vauMask, x, y);
                var expected = role == TileRole.None ? water.Roles[TileRole.Center] : water.Roles[role];
                Assert.Equal((uint)expected + 1, vau.Ground[Index(vau, x, y)]);
                if (Transitions.RoleOf(vauWater, x, y) == TileRole.None && role != TileRole.None)
                {
                    strip++;
                }
            }
        }

        foreach (var (x, y) in new[] { (62, 66), (62, 68), (62, 70) })
        {
            var role = Transitions.RoleOf(vauMask, x, y);
            Assert.True(vauWater[x, y], $"sem água na faixa do Vau em ({x}, {y})");
            Assert.True(role != TileRole.None && role != TileRole.Center, $"faixa do Vau com papel {role} em ({x}, {y})");
            Assert.NotEqual((uint)water.Roles[TileRole.Center] + 1, vau.Ground[Index(vau, x, y)]);
        }

        Assert.True(strip >= 4, $"faixa de água do Vau sem borda: {strip} células");
    }

    [Fact]
    public void Acabamento_mata_escura_do_chao_do_santuario_vai_para_o_chao_2_com_as_pecas_do_papel()
    {
        var inputs = LoadRealZone("orla-da-mata");
        var zone = TerrainGenerator.Generate(inputs);
        var block = inputs.Blocks.Find("mata_escura")!;
        var centers = block.Variations.Append(block.Roles[TileRole.Center]).ToHashSet();
        var area = zone.StampAreas.Single(a => a.Name == "santuario-arauto");
        var top = LayerMask(zone, zone.Ground2, block);
        var bottom = LayerMask(zone, zone.Ground, block);
        var mask = top.Clone();
        mask.UnionWith(bottom);

        // O chao do carimbo é todo de mata_escura: o retângulo inteiro conta
        // na máscara, inclusive onde o cascalho do chao_2 ficou por cima.
        Mark(mask, area.X, area.Y, area.X + area.Width - 1, area.Y + area.Height - 1);
        var lifted = 0;
        var edges = 0;
        for (var y = area.Y; y < area.Y + area.Height; y++)
        {
            for (var x = area.X; x < area.X + area.Width; x++)
            {
                var i = Index(zone, x, y);
                var where = $"({x}, {y})";
                Assert.False(zone.Ground2[i] == 0 && bottom[x, y], $"mata_escura no chao sem nada por cima em {where}");
                if (!top[x, y])
                {
                    continue;
                }

                lifted++;
                Assert.False(bottom[x, y], $"mata_escura dobrada no chao e no chao_2 em {where}");
                var tile = (int)zone.Ground2[i] - 1;
                var role = Transitions.RoleOf(mask, x, y);
                if (role == TileRole.Center || role == TileRole.None)
                {
                    Assert.True(centers.Contains(tile), $"miolo com tile {tile} em {where}");
                    continue;
                }

                edges++;
                Assert.True(block.Roles[role] == tile, $"papel {role} com tile {tile} em {where}");
            }
        }

        Assert.True(lifted >= 30, $"poucas células de mata_escura no chao_2 do santuário: {lifted}");
        Assert.True(edges > 0, "a mata_escura do santuário não ganhou nenhuma borda");
    }

    public static IEnumerable<object[]> WaterCases() =>
        new[] { new object[] { "exemplo" } }.Concat(RealZones());

    [Theory]
    [MemberData(nameof(WaterCases))]
    public void Acabamento_nenhum_objeto_mancha_florida_ou_detalhe_em_agua_nem_colado_nela(string id)
    {
        var inputs = id == "exemplo" ? LoadCase("exemplo.json") : LoadRealZone(id);
        var zone = TerrainGenerator.Generate(inputs);
        var near = GroundWater(inputs, zone);
        near.UnionWith(zone.Water);
        near = near.Dilate(1);

        foreach (var placed in zone.PlacedObjects)
        {
            foreach (var cell in inputs.Objects.Find(placed.Name)!.Cells)
            {
                Assert.False(near[placed.X + cell.Dx, placed.Y + cell.Dy], $"{id}: '{placed.Name}' em água ou colado nela em ({placed.X + cell.Dx}, {placed.Y + cell.Dy})");
            }
        }

        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                Assert.False(near[x, y] && zone.FlowerPatches[x, y], $"{id}: grama florida em água ou colada nela em ({x}, {y})");
                Assert.False(near[x, y] && zone.Details[x, y], $"{id}: detalhe em água ou colado nela em ({x}, {y})");
            }
        }
    }

    [Fact]
    public void Acabamento_detalhes_so_em_grama_lisa_com_os_tiles_da_lista_e_sem_mudar_a_grade()
    {
        var inputs = LoadCase("exemplo.json");
        var zone = Generate(inputs);
        var allowed = zone.Finishing.Details.Tiles.Select(t => (uint)t.Tile + 1).ToHashSet();
        var forbidden = zone.PathMask.Clone();
        forbidden.UnionWith(zone.Water);
        var radius = inputs.Terrain.PointProtection;
        foreach (var p in inputs.Zone.Points)
        {
            Mark(forbidden, p.X - radius, p.Y - radius, p.X + radius, p.Y + radius);
        }

        foreach (var e in inputs.Zone.Exits)
        {
            Mark(forbidden, e.X, e.Y, e.X + e.Width - 1, e.Y + e.Height - 1);
        }

        var count = 0;
        var withoutDetails = (uint[])zone.Decoration.Clone();
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                if (!zone.Details[x, y])
                {
                    continue;
                }

                count++;
                var i = Index(zone, x, y);
                Assert.Contains(zone.Decoration[i], allowed);
                Assert.False(forbidden[x, y], $"detalhe em caminho, água, saída ou ponto em ({x}, {y})");
                Assert.Equal(0u, zone.Ground2[i]);
                withoutDetails[i] = 0;
            }
        }

        Assert.True(count > 200, $"poucos detalhes: {count}");
        var with = GeneratedTilesets.Blocked(zone.Width, zone.Height, inputs.TilesetList, inputs.Tilesets, zone.Collision, zone.Ground, zone.Ground2, zone.Decoration, zone.Objects, zone.Above);
        var without = GeneratedTilesets.Blocked(zone.Width, zone.Height, inputs.TilesetList, inputs.Tilesets, zone.Collision, zone.Ground, zone.Ground2, withoutDetails, zone.Objects, zone.Above);
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                Assert.Equal(without[x, y], with[x, y]);
            }
        }
    }

    private static GeneratedZone GenerateWithDetails(ZoneGenInputs inputs, double density, double clustering)
    {
        var finishing = inputs.Terrain.Finishing;
        var details = finishing.Details with { Density = density, EdgeDensity = density, Clustering = clustering };
        return TerrainGenerator.Generate(inputs with { Zone = inputs.Zone with { Finishing = finishing with { Details = details } } });
    }

    private static double WindowVariance(GeneratedZone zone, int size)
    {
        var counts = new List<double>();
        for (var wy = 0; wy + size <= zone.Height; wy += size)
        {
            for (var wx = 0; wx + size <= zone.Width; wx += size)
            {
                var n = 0;
                for (var y = wy; y < wy + size; y++)
                {
                    for (var x = wx; x < wx + size; x++)
                    {
                        n += zone.Details[x, y] ? 1 : 0;
                    }
                }

                counts.Add(n);
            }
        }

        var mean = counts.Average();
        return counts.Sum(c => (c - mean) * (c - mean)) / counts.Count;
    }

    [Fact]
    public void Acabamento_agrupamento_concentra_os_detalhes_sem_mudar_muito_a_contagem_e_densidade_muda_a_contagem()
    {
        var inputs = LoadCase("exemplo.json");
        // Densidade alta para o efeito do ruído aparecer acima do sorteio de cada célula.
        var even = GenerateWithDetails(inputs, 0.3, 0);
        var clustered = GenerateWithDetails(inputs, 0.3, 1);
        var evenCount = even.Details.Count();
        var clusteredCount = clustered.Details.Count();

        Assert.True(clusteredCount > evenCount * 0.7 && clusteredCount < evenCount * 1.3, $"contagens: {evenCount} sem agrupamento, {clusteredCount} com");
        Assert.True(WindowVariance(clustered, 8) > WindowVariance(even, 8), $"variância por janela: {WindowVariance(even, 8)} sem agrupamento, {WindowVariance(clustered, 8)} com");

        var sparse = GenerateWithDetails(inputs, 0.03, 0.6);
        var dense = GenerateWithDetails(inputs, 0.12, 0.6);
        Assert.True(sparse.Details.Count() < dense.Details.Count(), $"densidade 0,03: {sparse.Details.Count()}; 0,12: {dense.Details.Count()}");
    }

    [Fact]
    public void Acabamento_manchas_floridas_tem_transicao_e_somem_com_zero_tentativas()
    {
        var inputs = LoadCase("exemplo.json");
        var zone = Generate(inputs);
        Assert.True(zone.FlowerPatches.Count() >= 9, $"poucas células de manchas floridas: {zone.FlowerPatches.Count()}");
        AssertTransitions(inputs, zone);

        var finishing = inputs.Terrain.Finishing;
        var none = TerrainGenerator.Generate(inputs with
        {
            Zone = inputs.Zone with { Finishing = finishing with { FlowerPatches = finishing.FlowerPatches with { Attempts = 0 } } },
        });
        Assert.Equal(0, none.FlowerPatches.Count());
        AssertTransitions(inputs, none);
    }

    [Fact]
    public void Acabamento_composicao_poe_objetos_a_2_ou_3_tiles_do_carimbo_nunca_ao_sul_e_tudo_alcancavel()
    {
        var inputs = LoadCase(FinishingCase);
        var zone = Generate(inputs);
        var names = zone.Finishing.Composition.Objects.Select(o => o.Name).ToHashSet();

        Assert.NotEmpty(zone.ComposedObjects);
        foreach (var placed in zone.ComposedObjects)
        {
            Assert.Contains(placed.Name, names);
            var obj = inputs.Objects.Find(placed.Name)!;
            var ax = placed.X + obj.Anchor.Dx;
            var ay = placed.Y + obj.Anchor.Dy;
            var stamp = zone.StampAreas.Select(AreaOf).OrderBy(s => Finishing.DistanceToStamp(s, ax, ay)).First();
            var distance = Finishing.DistanceToStamp(stamp, ax, ay);
            Assert.True(distance is >= 2 and <= 3, $"'{placed.Name}' com a âncora a {distance} tiles do carimbo em ({ax}, {ay})");
            Assert.All(obj.Cells, c => Assert.True(placed.Y + c.Dy <= stamp.Y + stamp.Height - 1, $"'{placed.Name}' ao sul do carimbo em ({placed.X + c.Dx}, {placed.Y + c.Dy})"));
        }

        AssertReachable(Reread(TmjWriter.Write(zone), "acabamento-carimbo"), inputs.Zone.Seed);
    }

    [Fact]
    public void Acabamento_borda_de_clareira_tem_mais_objetos_que_o_campo_e_nenhum_objeto_na_clareira()
    {
        var inputs = LoadCase("exemplo.json");
        var zone = Generate(inputs);
        var anchors = new Mask(zone.Width, zone.Height);
        foreach (var placed in zone.PlacedObjects)
        {
            var obj = inputs.Objects.Find(placed.Name)!;
            anchors[placed.X + obj.Anchor.Dx, placed.Y + obj.Anchor.Dy] = true;
            foreach (var cell in obj.Cells)
            {
                Assert.False(zone.Clearings[placed.X + cell.Dx, placed.Y + cell.Dy], $"'{placed.Name}' na clareira em ({placed.X + cell.Dx}, {placed.Y + cell.Dy})");
            }
        }

        int border = 0, borderCells = 0, field = 0, fieldCells = 0;
        for (var y = 0; y < zone.Height; y++)
        {
            for (var x = 0; x < zone.Width; x++)
            {
                if (zone.Forest[x, y] || zone.Clearings[x, y])
                {
                    continue;
                }

                if (zone.ClearingBorder[x, y])
                {
                    borderCells++;
                    border += anchors[x, y] ? 1 : 0;
                }
                else
                {
                    fieldCells++;
                    field += anchors[x, y] ? 1 : 0;
                }
            }
        }

        Assert.True(borderCells > 0);
        Assert.True(border / (double)borderCells > field / (double)fieldCells, $"borda: {border}/{borderCells}; campo: {field}/{fieldCells}");
    }

    /// <summary>Configuração de 40×40 com um <c>acabamento</c> válido, trocado por <paramref name="from"/> → <paramref name="to"/>.</summary>
    private static string FinishingConfig(string from, string to)
    {
        const string Finishing = """
            {
              "blocosMaterial": ["terra", "areia"],
              "pisosDuros": [ { "nome": "deque", "tiles": [[657, 658], [658, 657]] } ],
              "detalhes": { "tiles": [ { "tile": 694, "peso": 1 } ], "densidade": 0.07, "densidadeBeira": 0.12, "agrupamento": 0.6, "escala": 6 },
              "manchasFloridas": { "tentativas": 10, "larguraMin": 3, "larguraMax": 6, "alturaMin": 3, "alturaMax": 5 },
              "bordaClareira": { "largura": 2, "densidade": 0.2 },
              "composicao": { "objetos": [ { "objeto": "barris", "peso": 2 } ], "porCarimbo": 2, "carimbos": [] }
            }
            """;
        var text = Finishing.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(Finishing, text);
        return $$"""
            {
              "semente": 3,
              "largura": 40,
              "altura": 40,
              "acabamento": {{text}},
              "saidas": [ { "nome": "saida_norte", "x": 16, "y": 0, "largura": 8, "altura": 2, "destino_zona": "vau-do-tharn", "destino_x": 80, "destino_y": 155 } ],
              "pontos": [ { "nome": "entrada", "tipo": "entrada", "x": 20, "y": 30 } ]
            }
            """;
    }

    [Theory]
    [InlineData("\"terra\", \"areia\"", "\"terra\", \"nao_existe\"", "'acabamento.blocosMaterial[1]'", "não existe")]
    [InlineData("\"objeto\": \"barris\"", "\"objeto\": \"nao_existe\"", "'acabamento.composicao.objetos[0].objeto'", "não existe")]
    [InlineData("\"objeto\": \"barris\"", "\"objeto\": \"lenha\"", "'acabamento.composicao.objetos[0].objeto'", "licencaConferida")]
    [InlineData("\"densidade\": 0.07", "\"densidade\": 1.5", "'acabamento.detalhes.densidade'", "fora do intervalo")]
    [InlineData("\"tile\": 694", "\"tile\": 5000", "'acabamento.detalhes.tiles[0].tile'", "lpc-terreno.tsj")]
    [InlineData("[[657, 658]", "[[657, 99999]", "'acabamento.pisosDuros[0].tiles[0][1]'", "lpc-terreno.tsj")]
    [InlineData("\"largura\": 2, \"densidade\": 0.2", "\"largura\": \"2\", \"densidade\": 0.2", "'acabamento.bordaClareira.largura'", "inteiro")]
    [InlineData("\"tentativas\": 10", "\"tentativas\": -1", "'acabamento.manchasFloridas.tentativas'", "fora do intervalo")]
    [InlineData("\"larguraMax\": 6", "\"larguraMax\": 2", "'acabamento.manchasFloridas.larguraMax'", "fora do intervalo")]
    [InlineData("\"carimbos\": []", "\"carimbos\": [ 3 ]", "'acabamento.composicao.carimbos[0]'", "nome de carimbo")]
    public void Acabamento_invalido_sai_com_codigo_2_citando_arquivo_e_campo(string from, string to, string field, string reason)
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "acabamento-ruim.json");
            File.WriteAllText(config, FinishingConfig(from, to));
            var target = Path.Combine(dir, "saida.tmj");

            var run = RunCli(Root, "teste", "--config", config, "--saida", target);

            Assert.Equal(ZoneGenCli.ExitConfig, run.Code);
            Assert.Contains(config, run.Err, StringComparison.Ordinal);
            Assert.Contains(field, run.Err, StringComparison.Ordinal);
            Assert.Contains(reason, run.Err, StringComparison.Ordinal);
            Assert.False(File.Exists(target));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Acabamento_valido_na_zona_troca_o_do_terreno_json()
    {
        var dir = NewTempDir();
        try
        {
            var config = Path.Combine(dir, "acabamento-bom.json");
            File.WriteAllText(config, FinishingConfig("\"tentativas\": 10", "\"tentativas\": 0"));
            var inputs = ZoneGenCli.Load(Root, config);
            Assert.NotNull(inputs.Zone.Finishing);
            Assert.Equal(new[] { "terra", "areia" }, inputs.Zone.Finishing!.MaterialBlocks);
            var zone = TerrainGenerator.Generate(inputs);
            Assert.Same(inputs.Zone.Finishing, zone.Finishing);
            Assert.Equal(0, zone.FlowerPatches.Count());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ------------------------------------------------------------ apoio

    private static Mask WalkablePath(GeneratedZone zone)
    {
        var walk = zone.PathMask.Clone();
        walk.UnionWith(zone.BridgeMask);
        walk.UnionWith(zone.FordMask);
        return walk;
    }

    private static void Mark(Mask mask, int x0, int y0, int x1, int y1)
    {
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                mask[x, y] = true;
            }
        }
    }

    private static HashSet<int> TilesOf(TerrainBlock block)
    {
        var set = block.Roles.Values.ToHashSet();
        set.UnionWith(block.Variations);
        return set;
    }

    private static Mask GridMask(ZoneGrid grid)
    {
        var mask = new Mask(grid.Width, grid.Height);
        for (var y = 0; y < grid.Height; y++)
        {
            for (var x = 0; x < grid.Width; x++)
            {
                mask[x, y] = grid.IsBlocked(x, y);
            }
        }

        return mask;
    }
}
