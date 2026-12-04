using System.Collections.Generic;
using Godot;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Minimapa básico, no canto superior direito da janela: o terreno da zona
/// (cor média do tile visível mais de cima, com os bloqueados escurecidos, ou
/// livre e bloqueado pela grade quando nenhuma camada dá cor; ver
/// <see cref="MinimapTerrain"/>), as saídas destacadas, os
/// NPCs da zona (pontos <c>npc</c>), os marcadores de missão recebidos do
/// servidor ("!" e "?"), os pontos <c>local</c> dos objetivos <c>ir_ate</c>
/// ativos e incompletos, o destino da caminhada automática (tile ou área da
/// etapa atual), os outros membros do grupo na mesma zona e a posição
/// do próprio jogador. A imagem tem 1 pixel por tile e é desenhada com filtro
/// nearest, ampliada por um fator inteiro. Ver
/// <c>docs/tecnico/interface-de-missoes.md</c>,
/// <c>docs/tecnico/caminhada-automatica.md</c> e
/// <c>docs/tecnico/interface-de-chat-e-grupo.md</c>.
/// </summary>
/// <remarks>
/// Os membros do grupo aparecem desde o marco 7 (só os da zona atual). Fora do
/// escopo desta versão: outros jogadores e PK (depois do nível 30), e a seta
/// até um <c>local</c> de outra zona. O minimapa não mostra nenhum deles.
/// </remarks>
public partial class Minimap : Control
{
    /// <summary>
    /// Pixels de minimapa por tile (fator inteiro). PROVISÓRIO: ajuste de
    /// interface; 1 dá 160×160 px numa zona de 160×160 tiles.
    /// </summary>
    public const int PixelsPerTile = 1;

    /// <summary>Distância até a borda da janela, em pixels. PROVISÓRIO.</summary>
    public const int Margin = 8;

    /// <summary>Lado do marcador do jogador, em pixels (ímpar, para ter centro). PROVISÓRIO.</summary>
    public const int MarkerSize = 3;

    /// <summary>Cor do tile livre. PROVISÓRIO: verde escuro.</summary>
    public static readonly Color FreeColor = Color.FromHtml("#3a5a2a");

    /// <summary>Cor do tile bloqueado. PROVISÓRIO: cinza escuro.</summary>
    public static readonly Color BlockedColor = Color.FromHtml("#2a2a2a");

    /// <summary>Cor das saídas. PROVISÓRIO: amarelo.</summary>
    public static readonly Color ExitColor = Color.FromHtml("#e0c040");

    /// <summary>
    /// Fator que escurece a cor de camada de um tile bloqueado (multiplica R,
    /// G e B). PROVISÓRIO: 0,7; separa mata e construções da grama e do caminho.
    /// </summary>
    public const float BlockedShade = 0.7f;

    /// <summary>
    /// Paleta passada ao <see cref="MinimapTerrain"/>: as cores livre,
    /// bloqueado e saída (em RGBA empacotado) e o <see cref="BlockedShade"/>.
    /// </summary>
    public static readonly MinimapPalette Palette = new(
        FreeColor.ToRgba32(), BlockedColor.ToRgba32(), ExitColor.ToRgba32(), BlockedShade);

    /// <summary>Contorno do minimapa. PROVISÓRIO: preto translúcido, 1 px.</summary>
    public static readonly Color BorderColor = new(0f, 0f, 0f, 0.6f);

    /// <summary>Cor do marcador do jogador (<see cref="EntityAvatar.SelfColor"/>). PROVISÓRIO.</summary>
    public static readonly Color MarkerColor = EntityAvatar.SelfColor;

    /// <summary>Contorno claro do marcador do jogador. PROVISÓRIO.</summary>
    public static readonly Color MarkerOutlineColor = EntityAvatar.SelfOutlineColor;

    /// <summary>Lado do ponto do NPC, em pixels (ímpar). PROVISÓRIO.</summary>
    public const int NpcDotSize = 3;

    /// <summary>Cor do ponto do NPC (<see cref="EntityAvatar.NpcColor"/>). PROVISÓRIO.</summary>
    public static readonly Color NpcColor = EntityAvatar.NpcColor;

    /// <summary>Contorno escuro do ponto do NPC. PROVISÓRIO.</summary>
    public static readonly Color NpcOutlineColor = new(0f, 0f, 0f, 0.8f);

    /// <summary>Cor do "!" e do "?" no minimapa. PROVISÓRIO: branco.</summary>
    public static readonly Color QuestMarkerColor = Color.FromHtml("#ffffff");

    /// <summary>Tamanho da fonte do "!" e do "?" no minimapa. PROVISÓRIO.</summary>
    public const int QuestMarkerFontSize = 10;

    /// <summary>Cor do quadrado vazado dos pontos <c>local</c>. PROVISÓRIO: ciano.</summary>
    public static readonly Color LocalColor = Color.FromHtml("#40c0e0");

    /// <summary>Lado mínimo do quadrado do ponto <c>local</c>, em pixels. PROVISÓRIO.</summary>
    public const int MinLocalSize = 3;

    /// <summary>Lado do ponto de membro do grupo, em pixels (ímpar). PROVISÓRIO.</summary>
    public const int PartyDotSize = 3;

    /// <summary>Cor do ponto de membro do grupo. PROVISÓRIO: azul claro do canal de grupo.</summary>
    public static readonly Color PartyColor = Color.FromHtml("#60c0ff");

    /// <summary>Contorno escuro do ponto de membro do grupo. PROVISÓRIO.</summary>
    public static readonly Color PartyOutlineColor = new(0f, 0f, 0f, 0.8f);

    /// <summary>Cor do destino da caminhada automática (<see cref="AutoWalkMarker.DestinationColor"/>). PROVISÓRIO.</summary>
    public static readonly Color WalkDestinationColor = AutoWalkMarker.DestinationColor;

    /// <summary>Lado do ponto do destino de 1 tile da caminhada, em pixels (ímpar). PROVISÓRIO: 3.</summary>
    public const int WalkDotSize = 3;

    private readonly List<TileBounds> _walkAreas = new();
    private readonly List<Vector2I> _npcTiles = new();
    private readonly List<Vector2I> _partyPixels = new();
    private readonly List<(Vector2I Tile, QuestMarker Marker)> _questMarkers = new();
    private readonly List<ZonePoint> _locals = new();

    private ImageTexture? _texture;
    private Vector2I _mapSize;
    private Vector2I? _markerPixel;

    /// <summary>Altura desenhada do minimapa, em pixels; 0 sem zona.</summary>
    public int DrawnHeight => _texture is null ? 0 : _mapSize.Y * PixelsPerTile;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>
    /// Refaz o minimapa para a zona: monta a imagem de 1 pixel por tile e
    /// ajusta o tamanho e a posição no canto.
    /// </summary>
    /// <param name="map">Zona montada.</param>
    /// <param name="terrainColors">
    /// Cores do terreno em RGBA empacotado, uma por tile em ordem de fileiras
    /// (<see cref="ZoneView.MinimapColors"/>). Com <c>null</c> (ou tamanho
    /// diferente do da zona), vale a classificação livre, bloqueado ou saída.
    /// </param>
    public void SetZone(ZoneMap map, IReadOnlyList<uint>? terrainColors)
    {
        var minimap = ZoneMinimap.FromMap(map);
        var data = new byte[minimap.Width * minimap.Height * 4];
        var useTerrain = terrainColors is not null && terrainColors.Count == minimap.Cells.Count;
        for (var i = 0; i < minimap.Cells.Count; i++)
        {
            var rgba = useTerrain
                ? terrainColors![i]
                : minimap.Cells[i] switch
                {
                    MinimapCell.Exit => Palette.Exit,
                    MinimapCell.Blocked => Palette.Blocked,
                    _ => Palette.Free,
                };

            data[(i * 4) + 0] = (byte)(rgba >> 24);
            data[(i * 4) + 1] = (byte)(rgba >> 16);
            data[(i * 4) + 2] = (byte)(rgba >> 8);
            data[(i * 4) + 3] = (byte)rgba;
        }

        var image = Image.CreateFromData(minimap.Width, minimap.Height, false, Image.Format.Rgba8, data);
        _texture = ImageTexture.CreateFromImage(image);
        _mapSize = new Vector2I(minimap.Width, minimap.Height);
        _markerPixel = null;

        // NPCs ficam parados: a posição é a do ponto npc do mapa.
        _npcTiles.Clear();
        foreach (var point in map.Points)
        {
            if (point.Type == ZonePointType.Npc)
            {
                _npcTiles.Add(new Vector2I(point.X, point.Y));
            }
        }

        _questMarkers.Clear();
        _locals.Clear();
        _partyPixels.Clear();
        _walkAreas.Clear();

        var size = _mapSize * PixelsPerTile;
        SetAnchorsPreset(LayoutPreset.TopRight);
        OffsetLeft = -(size.X + Margin);
        OffsetRight = -Margin;
        OffsetTop = Margin;
        OffsetBottom = Margin + size.Y;

        QueueRedraw();
    }

    /// <summary>
    /// Move o marcador do jogador. A posição é em tiles, com fração (o centro
    /// do tile (x, y) é x + 0,5, y + 0,5).
    /// </summary>
    public void SetPlayerTile(Vector2 tilePosition)
    {
        if (_texture is null)
        {
            return;
        }

        var pixel = new Vector2I(
            Mathf.FloorToInt(tilePosition.X * PixelsPerTile),
            Mathf.FloorToInt(tilePosition.Y * PixelsPerTile));
        if (_markerPixel != pixel)
        {
            _markerPixel = pixel;
            QueueRedraw();
        }
    }

    /// <summary>Esconde o marcador do jogador (sem boneco próprio na zona).</summary>
    public void HidePlayer()
    {
        if (_markerPixel is not null)
        {
            _markerPixel = null;
            QueueRedraw();
        }
    }

    /// <summary>
    /// Troca os marcadores de missão (tile do boneco do NPC e o marcador
    /// recebido) e os pontos <c>local</c> a desenhar (já escolhidos por
    /// <see cref="QuestMapPoints"/>).
    /// </summary>
    public void SetQuestOverlay(
        IReadOnlyList<(Vector2I Tile, QuestMarker Marker)> markers, IReadOnlyList<ZonePoint> locals)
    {
        _questMarkers.Clear();
        _questMarkers.AddRange(markers);
        _locals.Clear();
        _locals.AddRange(locals);
        QueueRedraw();
    }

    /// <summary>
    /// Troca os membros do grupo a desenhar (já escolhidos por
    /// <see cref="Valdren.Shared.Parties.PartyMapPoints"/>), com a posição em
    /// tiles com fração, como em <see cref="SetPlayerTile"/>. Só redesenha
    /// quando algum ponto muda de pixel.
    /// </summary>
    public void SetPartyMembers(IReadOnlyList<(int EntityId, Vector2 Tile)> members)
    {
        var changed = members.Count != _partyPixels.Count;
        for (var i = 0; i < members.Count; i++)
        {
            var tile = members[i].Tile;
            var pixel = new Vector2I(
                Mathf.FloorToInt(tile.X * PixelsPerTile),
                Mathf.FloorToInt(tile.Y * PixelsPerTile));
            if (i < _partyPixels.Count)
            {
                if (_partyPixels[i] != pixel)
                {
                    _partyPixels[i] = pixel;
                    changed = true;
                }
            }
            else
            {
                _partyPixels.Add(pixel);
            }
        }

        if (_partyPixels.Count > members.Count)
        {
            _partyPixels.RemoveRange(members.Count, _partyPixels.Count - members.Count);
        }

        if (changed)
        {
            QueueRedraw();
        }
    }

    /// <summary>
    /// Troca o destino da caminhada automática a desenhar: o tile ou as áreas
    /// da etapa atual na zona atual; <c>null</c> ou vazia esconde.
    /// </summary>
    public void SetWalkDestination(IReadOnlyList<TileBounds>? areas)
    {
        var next = areas ?? [];
        var same = next.Count == _walkAreas.Count;
        for (var i = 0; same && i < next.Count; i++)
        {
            same = next[i] == _walkAreas[i];
        }

        if (same)
        {
            return;
        }

        _walkAreas.Clear();
        _walkAreas.AddRange(next);
        QueueRedraw();
    }

    /// <summary>Tira a zona, os NPCs, os marcadores, os pontos <c>local</c>, os membros do grupo e o destino da caminhada.</summary>
    public void Clear()
    {
        _texture = null;
        _mapSize = Vector2I.Zero;
        _markerPixel = null;
        _npcTiles.Clear();
        _questMarkers.Clear();
        _locals.Clear();
        _partyPixels.Clear();
        _walkAreas.Clear();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_texture is null)
        {
            return;
        }

        var size = _mapSize * PixelsPerTile;
        // Fundo 1 px maior de cada lado: a textura cobre o meio e sobra o contorno.
        DrawRect(new Rect2(-1, -1, size.X + 2, size.Y + 2), BorderColor);
        DrawTextureRect(_texture, new Rect2(Vector2.Zero, size), tile: false);

        // Pontos local: quadrado vazado do tamanho do raio.
        foreach (var local in _locals)
        {
            var side = Mathf.Max((2 * local.Radius) + 1, MinLocalSize) * PixelsPerTile;
            var center = new Vector2((local.X + 0.5f) * PixelsPerTile, (local.Y + 0.5f) * PixelsPerTile);
            var half = side / 2f;
            DrawRect(new Rect2(center.X - half + 0.5f, center.Y - half + 0.5f, side - 1, side - 1), LocalColor, filled: false, width: 1f);
        }

        // Destino da caminhada automática: ponto no tile, quadrado vazado na área.
        var walkHalf = WalkDotSize / 2;
        foreach (var area in _walkAreas)
        {
            if (area.MinX == area.MaxX && area.MinY == area.MaxY)
            {
                var at = new Vector2I(area.MinX, area.MinY) * PixelsPerTile;
                DrawRect(new Rect2(at.X - walkHalf, at.Y - walkHalf, WalkDotSize, WalkDotSize), WalkDestinationColor);
                continue;
            }

            DrawRect(
                new Rect2(
                    (area.MinX * PixelsPerTile) + 0.5f,
                    (area.MinY * PixelsPerTile) + 0.5f,
                    ((area.MaxX - area.MinX + 1) * PixelsPerTile) - 1,
                    ((area.MaxY - area.MinY + 1) * PixelsPerTile) - 1),
                WalkDestinationColor,
                filled: false,
                width: 1f);
        }

        // NPCs da zona: ponto com contorno escuro.
        var npcHalf = NpcDotSize / 2;
        foreach (var tile in _npcTiles)
        {
            var at = tile * PixelsPerTile;
            DrawRect(new Rect2(at.X - npcHalf - 1, at.Y - npcHalf - 1, NpcDotSize + 2, NpcDotSize + 2), NpcOutlineColor);
            DrawRect(new Rect2(at.X - npcHalf, at.Y - npcHalf, NpcDotSize, NpcDotSize), NpcColor);
        }

        // Marcadores recebidos, logo acima do ponto do NPC.
        var font = GetThemeDefaultFont();
        foreach (var (tile, marker) in _questMarkers)
        {
            var text = QuestTexts.Marker(marker);
            if (text.Length == 0 || font is null)
            {
                continue;
            }

            var at = tile * PixelsPerTile;
            const float boxWidth = 12f;
            DrawString(
                font,
                new Vector2(at.X - (boxWidth / 2f) + 0.5f, at.Y - npcHalf - 2),
                text,
                HorizontalAlignment.Center,
                boxWidth,
                QuestMarkerFontSize,
                QuestMarkerColor);
        }

        // Membros do grupo na zona: ponto com contorno escuro, por baixo do marcador do jogador.
        var partyHalf = PartyDotSize / 2;
        foreach (var memberPixel in _partyPixels)
        {
            var at = new Vector2I(Mathf.Clamp(memberPixel.X, 0, size.X - 1), Mathf.Clamp(memberPixel.Y, 0, size.Y - 1));
            DrawRect(new Rect2(at.X - partyHalf - 1, at.Y - partyHalf - 1, PartyDotSize + 2, PartyDotSize + 2), PartyOutlineColor);
            DrawRect(new Rect2(at.X - partyHalf, at.Y - partyHalf, PartyDotSize, PartyDotSize), PartyColor);
        }

        if (_markerPixel is { } pixel)
        {
            var half = MarkerSize / 2;
            var clamped = new Vector2I(Mathf.Clamp(pixel.X, 0, size.X - 1), Mathf.Clamp(pixel.Y, 0, size.Y - 1));
            DrawRect(new Rect2(clamped.X - half - 1, clamped.Y - half - 1, MarkerSize + 2, MarkerSize + 2), MarkerOutlineColor);
            DrawRect(new Rect2(clamped.X - half, clamped.Y - half, MarkerSize, MarkerSize), MarkerColor);
        }
    }
}
