using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Desenha a zona indicada pelo servidor. Lê <c>data/zones/&lt;id&gt;.tmj</c> e
/// os tilesets externos dos recursos embutidos, com os leitores de
/// <c>Valdren.Shared</c> (os mesmos do servidor), monta um <see cref="TileSet"/>
/// em tempo de execução e desenha uma <see cref="TileMapLayer"/> por camada
/// presente, com filtro de textura nearest. A grade guardada em <see cref="Map"/>
/// é a mesma do servidor: a camada <c>colisao</c> somada aos tiles com
/// <c>colide</c> dos tilesets (<see cref="ZoneCollision"/>).
/// </summary>
/// <remarks>
/// <para>
/// Ordem dos filhos e Z: <c>chao</c>, <c>chao_2</c> e <c>decoracao</c> com
/// <see cref="GroundZIndex"/> (por baixo de tudo); <c>objetos</c> com Y-sort e
/// <c>ZIndex</c> 0, ordenada junto com os bonecos (<c>World</c>,
/// <c>World/ZoneView</c> e <c>World/Avatars</c> têm <c>y_sort_enabled</c>; a
/// regra está em <see cref="ZoneDepth"/>); <c>acima</c> com
/// <see cref="AboveZIndex"/>, por cima dos bonecos, com um shader que a deixa
/// semitransparente num círculo em volta do próprio jogador quando ele está
/// embaixo dela (<see cref="SetAboveFade"/>). As camadas opcionais ausentes não
/// criam nó.
/// </para>
/// <para>
/// Os tiles animados do tileset viram tiras (<see cref="ZoneTileAnimations"/>):
/// uma fonte de atlas própria com os quadros lado a lado, e os tiles originais
/// continuam usáveis sozinhos. O minimapa recebe a imagem detalhada da zona,
/// com as miniaturas das camadas compostas de baixo para cima
/// (<see cref="MinimapImage"/>, #234). Os bits de espelhamento e
/// rotação dos GIDs continuam ignorados: o tile é desenhado sem espelhar (ver
/// <c>docs/tecnico/formato-de-zona.md</c>).
/// </para>
/// </remarks>
public partial class ZoneView : Node2D
{
    /// <summary>Tamanho do tile em pixels (decidido: 32 px).</summary>
    public const int TileSize = TmjZoneReader.TileSize;

    /// <summary><c>ZIndex</c> das camadas <c>chao</c>, <c>chao_2</c> e <c>decoracao</c>. PROVISÓRIO.</summary>
    public const int GroundZIndex = -1;

    /// <summary>
    /// <c>ZIndex</c> da camada <c>acima</c>: por cima dos bonecos e abaixo da
    /// mira de área (6), dos nomes (7) e dos números de dano (10). PROVISÓRIO.
    /// </summary>
    public const int AboveZIndex = 5;

    /// <summary>Raio do círculo semitransparente da camada <c>acima</c>, em pixels. PROVISÓRIO: 1,5 tile.</summary>
    public const float AboveFadeRadius = 48f;

    /// <summary>
    /// Quanto o centro do círculo sobe a partir do centro do tile do boneco,
    /// em pixels, até o meio do corpo. PROVISÓRIO.
    /// </summary>
    public const float AboveFadeLift = 16f;

    /// <summary>Alfa da camada <c>acima</c> dentro do círculo. PROVISÓRIO: 0,35.</summary>
    public const float AboveFadeAlpha = 0.35f;

    /// <summary>Tempo da transição entre opaco e semitransparente, em segundos. PROVISÓRIO.</summary>
    public const double AboveFadeSeconds = 0.15;

    // Reduz o alfa num círculo em volta de 'center' (coordenadas de mundo),
    // na medida de 'strength' (0 opaco, 1 alfa 'fade_alpha' no meio do círculo).
    private const string AboveShaderCode = """
        shader_type canvas_item;

        uniform vec2 center = vec2(0.0);
        uniform float radius = 48.0;
        uniform float strength = 0.0;
        uniform float fade_alpha = 0.35;

        varying vec2 world_pos;

        void vertex() {
            world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
        }

        void fragment() {
            float inside = 1.0 - smoothstep(radius * 0.75, radius, distance(world_pos, center));
            COLOR.a *= mix(1.0, fade_alpha, inside * strength);
        }
        """;

    private readonly List<TileMapLayer> _layers = new();
    private ShaderMaterial? _aboveMaterial;
    private float _aboveStrength;

    /// <summary>Id da zona desenhada; <c>null</c> sem zona.</summary>
    public string? ZoneId { get; private set; }

    /// <summary>Zona montada (grade, saídas e camadas); <c>null</c> sem zona.</summary>
    public ZoneMap? Map { get; private set; }

    /// <summary>
    /// Pixels do minimapa por tile na imagem detalhada (#234). PROVISÓRIO: 4
    /// (384×384 numa zona de 96×96; o tile de 32 px divide em blocos de 8×8).
    /// </summary>
    public const int MinimapCellsPerTile = 4;

    /// <summary>
    /// Imagem detalhada do minimapa, com <see cref="MinimapCellsPerTile"/>
    /// pixels por tile (<see cref="MinimapTerrain.ComposeDetailed"/>); <c>null</c> sem zona.
    /// </summary>
    public MinimapImage? MinimapImage { get; private set; }

    /// <summary>
    /// Luzes da zona: os pontos <c>luz</c> e os tiles com <c>luz</c>
    /// (<see cref="ZoneLights.Collect"/>); vazia sem zona.
    /// </summary>
    public IReadOnlyList<ZoneLight> Lights { get; private set; } = Array.Empty<ZoneLight>();

    /// <summary>Luz ambiente da zona (<c>luz_ambiente</c>); <c>null</c> sem zona ou sem a propriedade.</summary>
    public ZoneColor? AmbientLight { get; private set; }

    /// <summary>
    /// Troca a zona desenhada pela zona do id informado. Em caso de falha, a
    /// zona anterior é limpa e nada é desenhado.
    /// </summary>
    /// <param name="zoneId">Id vindo do servidor; conferido antes de virar nome de recurso.</param>
    /// <param name="error">Detalhe técnico da falha, para o registro; vazio com sucesso.</param>
    /// <returns><c>true</c> se a zona foi montada.</returns>
    public bool TryLoad(string? zoneId, out string error)
    {
        Clear();

        if (!ZoneAssets.IsValidZoneId(zoneId))
        {
            error = "id de zona fora do formato aceito (letras minúsculas, algarismos e hífen).";
            return false;
        }

        try
        {
            Build(zoneId!);
            ZoneId = zoneId;
            error = string.Empty;
            return true;
        }
        catch (Exception ex) when (ex is ZoneFormatException or IOException or InvalidDataException or ArgumentException)
        {
            Clear();
            error = ex.Message;
            return false;
        }
    }

    /// <summary>Tira a zona desenhada, se houver.</summary>
    public void Clear()
    {
        foreach (var layer in _layers)
        {
            // Sai da árvore já, para a próxima zona usar os mesmos nomes.
            RemoveChild(layer);
            layer.Free();
        }

        _layers.Clear();
        _aboveMaterial = null;
        _aboveStrength = 0f;
        ZoneId = null;
        Map = null;
        MinimapImage = null;
        Lights = Array.Empty<ZoneLight>();
        AmbientLight = null;
    }

    /// <summary>
    /// Aproxima a transparência da camada <c>acima</c> em volta do jogador de
    /// 1 (embaixo) ou de 0 (fora), em <see cref="AboveFadeSeconds"/>. Sem a
    /// camada <c>acima</c>, não faz nada.
    /// </summary>
    /// <param name="worldCenter">Posição do boneco (centro do tile), em pixels de mundo.</param>
    /// <param name="under">Se o jogador está embaixo da camada (<see cref="ZoneDepth.IsUnderAbove"/>).</param>
    /// <param name="delta">Tempo do quadro, em segundos.</param>
    public void SetAboveFade(Vector2 worldCenter, bool under, double delta)
    {
        if (_aboveMaterial is null)
        {
            return;
        }

        var target = under ? 1f : 0f;
        var step = (float)(delta / AboveFadeSeconds);
        _aboveStrength = Mathf.MoveToward(_aboveStrength, target, step);
        _aboveMaterial.SetShaderParameter("center", worldCenter - new Vector2(0f, AboveFadeLift));
        _aboveMaterial.SetShaderParameter("strength", _aboveStrength);
    }

    private void Build(string zoneId)
    {
        var mapPath = ZoneAssets.ZoneResourcePath(zoneId);
        var map = TmjZoneReader.Read(ZoneResources.ReadText(mapPath), mapPath);

        var tileSet = new TileSet { TileSize = new Vector2I(TileSize, TileSize) };
        var tilesets = ZoneTilesetLoader.LoadAll(map, mapPath, ZoneResources.ReadText);

        // Imagens em RGBA8, guardadas só durante o Build (tiras e cor média).
        var images = new Image[map.Tilesets.Count];
        for (var i = 0; i < map.Tilesets.Count; i++)
        {
            var tilesetPath = ZoneAssets.ResolveRelativePath(mapPath, map.Tilesets[i].Source);
            images[i] = LoadImage(tilesetPath, tilesets[i]);
            tileSet.AddSource(CreateAtlas(images[i], tilesets[i]), i);
        }

        // Tiles animados: uma tira por tile, numa fonte própria.
        var strips = new Dictionary<(int TilesetIndex, int LocalId), int>();
        foreach (var strip in ZoneTileAnimations.Plan(tilesets))
        {
            tileSet.AddSource(CreateStrip(images[strip.TilesetIndex], tilesets[strip.TilesetIndex], strip), strip.SourceId);
            strips[(strip.TilesetIndex, strip.LocalId)] = strip.SourceId;
        }

        // Mesma grade do servidor (camada 'colisao' somada aos tiles com 'colide'),
        // para o minimapa e a câmera.
        map = ZoneCollision.Apply(map, tilesets, mapPath);

        var created = new List<TileMapLayer>();
        ShaderMaterial? aboveMaterial = null;
        MinimapImage minimapImage;

        // Luzes dos pontos 'luz' e dos tiles com 'luz', para o ZoneLighting.
        var lights = ZoneLights.Collect(map, tilesets, mapPath);
        try
        {
            // Ordem dos filhos = ordem de desenho: chao, chao_2, decoracao, objetos, acima.
            foreach (var (name, layer) in map.DrawLayers())
            {
                var node = CreateLayer(name, tileSet, layer, map.Tilesets, tilesets, strips, mapPath);
                created.Add(node);
                switch (name)
                {
                    case TmjZoneReader.ObjectsLayer:
                        node.YSortEnabled = true;
                        node.ZIndex = 0;
                        break;
                    case TmjZoneReader.AboveLayer:
                        node.ZIndex = AboveZIndex;
                        aboveMaterial = CreateAboveMaterial();
                        node.Material = aboveMaterial;
                        break;
                    default:
                        node.ZIndex = GroundZIndex;
                        break;
                }
            }

            minimapImage = ComposeMinimap(map, tilesets, images);
        }
        catch
        {
            // Fora da árvore: libera já, para não sobrar nó órfão.
            foreach (var node in created)
            {
                node.Free();
            }

            throw;
        }

        foreach (var node in created)
        {
            AddChild(node);
            _layers.Add(node);
        }

        _aboveMaterial = aboveMaterial;
        _aboveStrength = 0f;
        Map = map;
        MinimapImage = minimapImage;
        Lights = lights;
        AmbientLight = map.AmbientLight;
    }

    private static MinimapImage ComposeMinimap(ZoneMap map, IReadOnlyList<ZoneTileset> tilesets, Image[] images)
    {
        // Só os tiles usados no mapa, com cache por (tileset, id).
        var data = new byte[images.Length][];
        var cache = new Dictionary<(int TilesetIndex, int LocalId), uint[]?>();
        uint[]? Miniature(int tilesetIndex, int localId)
        {
            if (cache.TryGetValue((tilesetIndex, localId), out var known))
            {
                return known;
            }

            data[tilesetIndex] ??= images[tilesetIndex].GetData();
            var tileset = tilesets[tilesetIndex];
            var width = images[tilesetIndex].GetWidth();
            uint[]? cells;
            if (tileset.TileWidth % MinimapCellsPerTile == 0 && tileset.TileHeight % MinimapCellsPerTile == 0)
            {
                cells = TileMiniature.Compute(data[tilesetIndex], width, tileset, localId, MinimapCellsPerTile);
            }
            else
            {
                // Tile que não divide em células iguais: a cor média em todas.
                cells = TileAverageColor.Compute(data[tilesetIndex], width, tileset, localId) is { } color
                    ? Enumerable.Repeat(color, MinimapCellsPerTile * MinimapCellsPerTile).ToArray()
                    : null;
            }

            cache[(tilesetIndex, localId)] = cells;
            return cells;
        }

        return MinimapTerrain.ComposeDetailed(map, Miniature, Minimap.Palette, MinimapCellsPerTile);
    }

    private static ShaderMaterial CreateAboveMaterial()
    {
        var material = new ShaderMaterial { Shader = new Shader { Code = AboveShaderCode } };
        material.SetShaderParameter("center", Vector2.Zero);
        material.SetShaderParameter("radius", AboveFadeRadius);
        material.SetShaderParameter("strength", 0f);
        material.SetShaderParameter("fade_alpha", AboveFadeAlpha);
        return material;
    }

    private static Image LoadImage(string tilesetPath, ZoneTileset tileset)
    {
        var imagePath = ZoneAssets.ResolveRelativePath(tilesetPath, tileset.Image);
        var image = new Image();
        var result = image.LoadPngFromBuffer(ZoneResources.ReadBytes(imagePath));
        if (result != Error.Ok)
        {
            throw new InvalidDataException($"Imagem '{imagePath}' não pôde ser lida como PNG ({result}).");
        }

        if (image.GetWidth() != tileset.ImageWidth || image.GetHeight() != tileset.ImageHeight)
        {
            throw new InvalidDataException(
                $"Imagem '{imagePath}' tem {image.GetWidth()}×{image.GetHeight()} px, mas '{tilesetPath}' declara {tileset.ImageWidth}×{tileset.ImageHeight}.");
        }

        // Mesmo formato em todas: o BlitRect das tiras e a cor média leem RGBA8.
        image.Convert(Image.Format.Rgba8);
        return image;
    }

    private static TileSetAtlasSource CreateAtlas(Image image, ZoneTileset tileset)
    {
        var atlas = new TileSetAtlasSource
        {
            Texture = ImageTexture.CreateFromImage(image),
            TextureRegionSize = new Vector2I(tileset.TileWidth, tileset.TileHeight),
            Margins = new Vector2I(tileset.Margin, tileset.Margin),
            Separation = new Vector2I(tileset.Spacing, tileset.Spacing),
        };

        for (var id = 0; id < tileset.TileCount; id++)
        {
            var (column, row) = tileset.GetAtlasCoords(id);
            atlas.CreateTile(new Vector2I(column, row));
        }

        return atlas;
    }

    private static TileSetAtlasSource CreateStrip(Image image, ZoneTileset tileset, ZoneTileStrip strip)
    {
        var width = tileset.TileWidth;
        var height = tileset.TileHeight;
        var frames = strip.Frames.Count;
        var stripImage = Image.CreateEmpty(frames * width, height, false, Image.Format.Rgba8);
        for (var i = 0; i < frames; i++)
        {
            var (column, row) = tileset.GetAtlasCoords(strip.Frames[i].LocalId);
            var source = new Rect2I(
                tileset.Margin + (column * (width + tileset.Spacing)),
                tileset.Margin + (row * (height + tileset.Spacing)),
                width,
                height);
            stripImage.BlitRect(image, source, new Vector2I(i * width, 0));
        }

        var atlas = new TileSetAtlasSource
        {
            Texture = ImageTexture.CreateFromImage(stripImage),
            TextureRegionSize = new Vector2I(width, height),
        };

        atlas.CreateTile(Vector2I.Zero);
        atlas.SetTileAnimationColumns(Vector2I.Zero, frames);
        atlas.SetTileAnimationFramesCount(Vector2I.Zero, frames);
        for (var i = 0; i < frames; i++)
        {
            atlas.SetTileAnimationFrameDuration(Vector2I.Zero, i, (float)ZoneTileAnimations.FrameSeconds(strip.Frames[i]));
        }

        return atlas;
    }

    private static TileMapLayer CreateLayer(
        string name,
        TileSet tileSet,
        ZoneTileLayer layer,
        IReadOnlyList<ZoneTilesetRef> refs,
        IReadOnlyList<ZoneTileset> tilesets,
        IReadOnlyDictionary<(int TilesetIndex, int LocalId), int> strips,
        string mapPath)
    {
        var node = new TileMapLayer
        {
            Name = name,
            TileSet = tileSet,
            TextureFilter = TextureFilterEnum.Nearest,
        };

        try
        {
            for (var y = 0; y < layer.Height; y++)
            {
                for (var x = 0; x < layer.Width; x++)
                {
                    if (ZoneAssets.SplitGid(layer.GetGid(x, y), refs, mapPath) is not { } tile)
                    {
                        continue;
                    }

                    var tileset = tilesets[tile.TilesetIndex];
                    if (!tileset.Contains(tile.LocalId))
                    {
                        throw new ZoneFormatException(
                            mapPath,
                            $"o tile ({x}, {y}) da camada '{name}' usa o id local {tile.LocalId}, mas o tileset '{refs[tile.TilesetIndex].Source}' tem {tileset.TileCount} tiles.");
                    }

                    if (strips.TryGetValue((tile.TilesetIndex, tile.LocalId), out var stripSource))
                    {
                        // Tile animado: a tira própria, com os quadros lado a lado.
                        node.SetCell(new Vector2I(x, y), stripSource, Vector2I.Zero);
                        continue;
                    }

                    var (column, row) = tileset.GetAtlasCoords(tile.LocalId);
                    node.SetCell(new Vector2I(x, y), tile.TilesetIndex, new Vector2I(column, row));
                }
            }
        }
        catch
        {
            // Fora da árvore: libera já, para não sobrar nó órfão.
            node.Free();
            throw;
        }

        return node;
    }
}
