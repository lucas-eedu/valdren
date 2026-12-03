using System.Text;
using System.Text.Json;
using Valdren.Shared.World;
using Valdren.ZoneGen;

namespace Valdren.Tests;

/// <summary>
/// Testes do gerador de zonas v2, parte 1 (issue #144): terreno base,
/// transições, água, relevo, proteção, alcance, modo misto e validação.
/// </summary>
public sealed class ZoneGenTests
{
    private static readonly string Root = AppContext.BaseDirectory;
    private static readonly string CasesDir = Path.Combine(Root, "Geracao");
    private static readonly string ExamplePath = Path.Combine(CasesDir, "exemplo.json");

    private static ZoneGenInputs LoadCase(string name) => ZoneGenCli.Load(Root, Path.Combine(CasesDir, name));

    private static GeneratedZone Generate(ZoneGenInputs inputs, int? seed = null)
    {
        var zone = seed is { } s ? inputs.Zone with { Seed = s } : inputs.Zone;
        return TerrainGenerator.Generate(inputs.Terrain, inputs.Blocks, zone);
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
    public void Mapa_gerado_tem_96_por_96_um_tileset_e_camadas_em_csv()
    {
        var json = TmjWriter.Write(Generate(LoadCase("exemplo.json")));
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal(96, root.GetProperty("width").GetInt32());
        Assert.Equal(96, root.GetProperty("height").GetInt32());
        var tilesets = root.GetProperty("tilesets");
        Assert.Equal(1, tilesets.GetArrayLength());
        Assert.Equal(1, tilesets[0].GetProperty("firstgid").GetInt32());
        Assert.Equal("../tilesets/lpc-terreno.tsj", tilesets[0].GetProperty("source").GetString());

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

        Assert.Equal(new[] { "chao", "chao_2", "decoracao", "colisao", "saidas", "pontos" }, names);
    }

    [Fact]
    public void Mapa_gerado_passa_pelos_leitores_do_servidor_com_o_caminho_logico()
    {
        var json = TmjWriter.Write(Generate(LoadCase("exemplo.json")));
        const string logical = "data/zones/exemplo.tmj";

        var map = TmjZoneReader.Read(json, logical);
        var tilesets = ZoneTilesetLoader.LoadAll(map, logical, path => File.ReadAllText(Path.Combine(Root, path)));
        var combined = ZoneCollision.Apply(map, tilesets, logical);

        Assert.Single(tilesets);
        Assert.Equal(96, combined.Grid.Width);
        Assert.NotNull(combined.Ground2);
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
                else if (zone.Plateau[x, y])
                {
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
        var zone = TerrainGenerator.Generate(inputs.Terrain, inputs.Blocks, inputs.Zone with { Plateaus = plateaus });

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

        var ex = Assert.Throws<ConfigException>(() => ZoneGenConfig.ParseTerrain(text, path, blocks));

        Assert.Contains(path, ex.Message, StringComparison.Ordinal);
        Assert.Contains("blocoPlato", ex.Message, StringComparison.Ordinal);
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

    // ------------------------------------------------------------ apoio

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
