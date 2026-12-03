using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Desenha a zona indicada pelo servidor. Lê <c>data/zones/&lt;id&gt;.tmj</c> e
/// os tilesets externos dos recursos embutidos, com os leitores de
/// <c>Valdren.Shared</c> (os mesmos do servidor), monta um <see cref="TileSet"/>
/// em tempo de execução e desenha as camadas <c>chao</c> e <c>decoracao</c> em
/// dois <see cref="TileMapLayer"/>, com filtro de textura nearest. A grade
/// guardada em <see cref="Map"/> é a mesma do servidor: a camada <c>colisao</c>
/// somada aos tiles com <c>colide</c> dos tilesets (<see cref="ZoneCollision"/>).
/// </summary>
/// <remarks>
/// As camadas opcionais <c>chao_2</c>, <c>objetos</c> e <c>acima</c> e as
/// animações dos tiles são lidas, mas ainda não desenhadas (fica para a #142).
/// Os bits de espelhamento e rotação dos GIDs são ignorados: o tile é desenhado
/// sem espelhar (ver <c>docs/tecnico/formato-de-zona.md</c>).
/// </remarks>
public partial class ZoneView : Node2D
{
    /// <summary>Tamanho do tile em pixels (decidido: 32 px).</summary>
    public const int TileSize = TmjZoneReader.TileSize;

    private TileMapLayer? _ground;
    private TileMapLayer? _decoration;

    /// <summary>Id da zona desenhada; <c>null</c> sem zona.</summary>
    public string? ZoneId { get; private set; }

    /// <summary>Zona montada (grade, saídas e camadas); <c>null</c> sem zona.</summary>
    public ZoneMap? Map { get; private set; }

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
        foreach (var layer in new[] { _ground, _decoration })
        {
            if (layer is not null)
            {
                // Sai da árvore já, para a próxima zona usar os mesmos nomes.
                RemoveChild(layer);
                layer.Free();
            }
        }

        _ground = null;
        _decoration = null;
        ZoneId = null;
        Map = null;
    }

    private void Build(string zoneId)
    {
        var mapPath = ZoneAssets.ZoneResourcePath(zoneId);
        var map = TmjZoneReader.Read(ZoneResources.ReadText(mapPath), mapPath);

        var tileSet = new TileSet { TileSize = new Vector2I(TileSize, TileSize) };
        var tilesets = ZoneTilesetLoader.LoadAll(map, mapPath, ZoneResources.ReadText);
        for (var i = 0; i < map.Tilesets.Count; i++)
        {
            var tilesetPath = ZoneAssets.ResolveRelativePath(mapPath, map.Tilesets[i].Source);
            tileSet.AddSource(CreateAtlas(tilesetPath, tilesets[i]), i);
        }

        // Mesma grade do servidor (camada 'colisao' somada aos tiles com 'colide'),
        // para o minimapa e a câmera.
        map = ZoneCollision.Apply(map, tilesets, mapPath);

        var ground = CreateLayer(TmjZoneReader.GroundLayer, tileSet, map.Ground, map.Tilesets, tilesets, mapPath);
        TileMapLayer decoration;
        try
        {
            decoration = CreateLayer(TmjZoneReader.DecorationLayer, tileSet, map.Decoration, map.Tilesets, tilesets, mapPath);
        }
        catch
        {
            // Fora da árvore: libera já, para não sobrar nó órfão.
            ground.Free();
            throw;
        }

        // Ordem dos filhos = ordem de desenho: chão embaixo, decoração em cima.
        AddChild(ground);
        AddChild(decoration);
        _ground = ground;
        _decoration = decoration;
        Map = map;
    }

    private static TileSetAtlasSource CreateAtlas(string tilesetPath, ZoneTileset tileset)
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

    private static TileMapLayer CreateLayer(
        string name,
        TileSet tileSet,
        ZoneTileLayer layer,
        IReadOnlyList<ZoneTilesetRef> refs,
        IReadOnlyList<ZoneTileset> tilesets,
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
