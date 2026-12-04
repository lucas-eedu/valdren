using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Appearance;
using Valdren.Shared.Interface;
using Valdren.Shared.Messages;
using Valdren.Shared.Quests;
using Valdren.Shared.World;
using NVector2 = System.Numerics.Vector2;

namespace Valdren.Client;

/// <summary>
/// Minimapa redondo e detalhado, no canto inferior direito (#234): a imagem
/// da zona com <see cref="ZoneView.MinimapCellsPerTile"/> pixels por tile
/// (<see cref="MinimapTerrain.ComposeDetailed"/>), reduzida para cada nível
/// de zoom (<see cref="MinimapView.ZoomLevels"/>) e recortada num círculo
/// centrado no jogador (<see cref="MinimapViewport"/>), com moldura, a barra
/// do nome da zona (<see cref="ZoneDisplayNames"/>) e os botões zoom +, zoom −
/// e centralizar, todos desenhados em código. Marcadores: NPCs com "!" e "?",
/// membros do grupo, pontos <c>local</c>, destino da caminhada automática,
/// objetivo da missão atual (preso à borda quando está fora) e a seta do
/// jogador na direção do boneco. Ver <c>docs/tecnico/minimapa.md</c>.
/// </summary>
/// <remarks>
/// Mouse: a roda sobre o círculo muda o zoom; arrastar o círculo com o botão
/// esquerdo desloca a vista; clique sem arrasto avisa <see cref="TileClicked"/>
/// (a cena principal para o macro de caça e anda até o tile). Só o círculo,
/// os botões e a barra do nome pegam o mouse; o resto do retângulo deixa o
/// clique passar para o mundo. Fora do escopo: outros jogadores, PK e a área
/// de caça da #232.
/// </remarks>
public partial class Minimap : Control
{
    /// <summary>Clique sem arrasto num tile da zona dentro do círculo.</summary>
    public event Action<Vector2I>? TileClicked;

    /// <summary>Cor do tile livre (fundo, sem miniatura). PROVISÓRIO: verde escuro.</summary>
    public static readonly Color FreeColor = Color.FromHtml("#3a5a2a");

    /// <summary>Cor do tile bloqueado (fundo, sem miniatura). PROVISÓRIO: cinza escuro.</summary>
    public static readonly Color BlockedColor = Color.FromHtml("#2a2a2a");

    /// <summary>Cor das saídas. PROVISÓRIO: amarelo.</summary>
    public static readonly Color ExitColor = Color.FromHtml("#e0c040");

    /// <summary>
    /// Fator que escurece um tile bloqueado (multiplica R, G e B). PROVISÓRIO:
    /// 0,7; separa mata e construções da grama e do caminho.
    /// </summary>
    public const float BlockedShade = 0.7f;

    /// <summary>
    /// Paleta passada ao <see cref="MinimapTerrain"/>: as cores livre,
    /// bloqueado e saída (em RGBA empacotado) e o <see cref="BlockedShade"/>.
    /// </summary>
    public static readonly MinimapPalette Palette = new(
        FreeColor.ToRgba32(), BlockedColor.ToRgba32(), ExitColor.ToRgba32(), BlockedShade);

    /// <summary>Cor dentro do círculo e fora da zona. PROVISÓRIO: #101010 opaco.</summary>
    public static readonly Color OutsideColor = Color.FromHtml("#101010");

    /// <summary>Anel da moldura. PROVISÓRIO: marrom no tom do <c>panel_brown</c> do kit Kenney.</summary>
    public static readonly Color FrameColor = Color.FromHtml("#7a5534");

    /// <summary>Filete interno da moldura e borda da barra e dos botões. PROVISÓRIO: bege.</summary>
    public static readonly Color FrameLightColor = Color.FromHtml("#e8d3a8");

    /// <summary>Contorno externo da moldura, 1 px. PROVISÓRIO: marrom quase preto.</summary>
    public static readonly Color FrameOutlineColor = Color.FromHtml("#1c130b");

    /// <summary>Fundo da barra do nome da zona. PROVISÓRIO: marrom escuro translúcido.</summary>
    public static readonly Color ZoneBarColor = new(0.23f, 0.15f, 0.09f, 0.85f);

    /// <summary>Cor do nome da zona. PROVISÓRIO: bege claro.</summary>
    public static readonly Color ZoneNameColor = Color.FromHtml("#f4e8cc");

    /// <summary>Tamanho da fonte do nome da zona. PROVISÓRIO: 13.</summary>
    public const int ZoneNameFontSize = 13;

    /// <summary>Fundo dos botões. PROVISÓRIO: o marrom da moldura.</summary>
    public static readonly Color ButtonColor = Color.FromHtml("#7a5534");

    /// <summary>Fundo do botão sob o mouse. PROVISÓRIO: marrom mais claro.</summary>
    public static readonly Color ButtonHoverColor = Color.FromHtml("#9a7048");

    /// <summary>Desenho do botão (+, − e mira). PROVISÓRIO: bege claro.</summary>
    public static readonly Color ButtonGlyphColor = Color.FromHtml("#f4e8cc");

    /// <summary>Desenho do botão de zoom já no limite. PROVISÓRIO: bege apagado.</summary>
    public static readonly Color ButtonDisabledGlyphColor = new(0.96f, 0.91f, 0.8f, 0.35f);

    /// <summary>Lado da seta do jogador, em pixels. PROVISÓRIO: 7.</summary>
    public const float ArrowSize = 7f;

    /// <summary>Cor da seta do jogador (<see cref="EntityAvatar.SelfColor"/>). PROVISÓRIO.</summary>
    public static readonly Color MarkerColor = EntityAvatar.SelfColor;

    /// <summary>Contorno da seta do jogador. PROVISÓRIO.</summary>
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

    /// <summary>Lado do losango do objetivo da missão atual, em pixels. PROVISÓRIO: 7.</summary>
    public const float QuestGoalSize = 7f;

    /// <summary>Cor do losango do objetivo da missão atual. PROVISÓRIO: amarelo do nome da missão.</summary>
    public static readonly Color QuestGoalColor = Color.FromHtml("#f0d040");

    /// <summary>Contorno do losango do objetivo. PROVISÓRIO.</summary>
    public static readonly Color QuestGoalOutlineColor = new(0f, 0f, 0f, 0.8f);

    // Disposição na base, relativa ao retângulo do nó (MinimapLayout.Map).
    private static readonly MinimapLayout BaseLayout =
        MinimapLayout.For(ActionBarHud.BaseWidth, ActionBarHud.BaseHeight);

    private static readonly Vector2 CircleCenter = new(
        BaseLayout.CenterX - BaseLayout.Map.X, BaseLayout.CenterY - BaseLayout.Map.Y);

    private const float MapRadius = MinimapLayout.MapDiameter / 2f;
    private const float OuterRadius = MinimapLayout.OuterDiameter / 2f;

    private readonly MinimapView _view = new();
    private readonly MinimapImage?[] _levels = new MinimapImage?[MinimapView.ZoomLevels.Count];
    private readonly uint[] _circlePixels = new uint[MinimapLayout.MapDiameter * MinimapLayout.MapDiameter];
    private readonly byte[] _circleBytes = new byte[MinimapLayout.MapDiameter * MinimapLayout.MapDiameter * 4];

    private readonly List<TileBounds> _walkAreas = new();
    private readonly List<TileBounds> _questGoalAreas = new();
    private readonly List<Vector2I> _npcTiles = new();
    private readonly List<Vector2> _partyTiles = new();
    private readonly List<(Vector2I Tile, QuestMarker Marker)> _questMarkers = new();
    private readonly List<ZonePoint> _locals = new();

    private ImageTexture? _texture;
    private Vector2I _mapSize;
    private string _zoneName = string.Empty;
    private Vector2? _playerTile;
    private SpriteFacing _facing = SpriteFacing.Down;
    private Vector2I _playerKey = new(int.MinValue, int.MinValue);

    // Centro do recorte já desenhado (em pixels do nível) e o zoom dele.
    private Vector2I _renderedCenter = new(int.MinValue, int.MinValue);
    private int _renderedZoom = -1;
    private Vector2 _renderCenterTiles;

    private bool _pressing;
    private bool _dragging;
    private Vector2 _dragTotal;
    private int _hoveredButton = -1;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Nearest;
        AnchorToBottomRight(this, BaseLayout.Map);
        MouseExited += () => SetHoveredButton(-1);
    }

    /// <summary>
    /// Prende o controle ao canto inferior direito da janela, na posição do
    /// retângulo da base 960×540 (<see cref="MinimapLayout"/>); em janelas
    /// maiores, ele acompanha o canto.
    /// </summary>
    public static void AnchorToBottomRight(Control control, LayoutRect rect)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.SetAnchorsPreset(LayoutPreset.BottomRight);
        control.GrowHorizontal = GrowDirection.Begin;
        control.GrowVertical = GrowDirection.Begin;
        control.OffsetLeft = rect.X - ActionBarHud.BaseWidth;
        control.OffsetRight = rect.Right - ActionBarHud.BaseWidth;
        control.OffsetTop = rect.Y - ActionBarHud.BaseHeight;
        control.OffsetBottom = rect.Bottom - ActionBarHud.BaseHeight;
    }

    /// <summary>
    /// Refaz o minimapa para a zona: guarda as imagens de cada nível de zoom
    /// (a detalhada e as reduzidas), o nome da zona e os NPCs, e zera o
    /// deslocamento da vista. O zoom continua o mesmo.
    /// </summary>
    /// <param name="map">Zona montada.</param>
    /// <param name="image">Imagem detalhada (<see cref="ZoneView.MinimapImage"/>); <c>null</c> monta só pela grade.</param>
    /// <param name="zoneId">Id da zona, para o nome na barra.</param>
    public void SetZone(ZoneMap map, MinimapImage? image, string zoneId)
    {
        ArgumentNullException.ThrowIfNull(map);
        var detailed = image is not null && image.Width == map.Grid.Width * ZoneView.MinimapCellsPerTile
            && image.Height == map.Grid.Height * ZoneView.MinimapCellsPerTile
            ? image
            : MinimapTerrain.ComposeDetailed(map, (_, _) => null, Palette, ZoneView.MinimapCellsPerTile);

        for (var i = 0; i < _levels.Length; i++)
        {
            var factor = ZoneView.MinimapCellsPerTile / MinimapView.ZoomLevels[i];
            _levels[i] = factor <= 1 ? detailed : detailed.Downscale(factor);
        }

        _mapSize = new Vector2I(map.Grid.Width, map.Grid.Height);
        _zoneName = ZoneDisplayNames.For(zoneId);
        _playerTile = null;
        _playerKey = new Vector2I(int.MinValue, int.MinValue);
        _view.Center();
        _pressing = false;
        _dragging = false;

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
        _partyTiles.Clear();
        _walkAreas.Clear();
        _questGoalAreas.Clear();

        _texture ??= ImageTexture.CreateFromImage(
            Image.CreateEmpty(MinimapLayout.MapDiameter, MinimapLayout.MapDiameter, false, Image.Format.Rgba8));
        _renderedZoom = -1;
        RefreshTexture();
        QueueRedraw();
    }

    /// <summary>
    /// Move a seta do jogador. A posição é em tiles, com fração (o centro do
    /// tile (x, y) é x + 0,5, y + 0,5); a seta aponta para <paramref name="facing"/>.
    /// </summary>
    public void SetPlayerTile(Vector2 tilePosition, SpriteFacing facing)
    {
        if (_levels[0] is null)
        {
            return;
        }

        _playerTile = tilePosition;
        var ppt = ZoneView.MinimapCellsPerTile;
        var key = new Vector2I(Mathf.FloorToInt(tilePosition.X * ppt), Mathf.FloorToInt(tilePosition.Y * ppt));
        if (key != _playerKey || facing != _facing)
        {
            _playerKey = key;
            _facing = facing;
            RefreshTexture();
            QueueRedraw();
        }
    }

    /// <summary>Esconde a seta do jogador (sem boneco próprio na zona).</summary>
    public void HidePlayer()
    {
        if (_playerTile is not null)
        {
            _playerTile = null;
            _playerKey = new Vector2I(int.MinValue, int.MinValue);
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
    /// Troca as áreas do objetivo da missão atual na zona atual
    /// (<see cref="QuestDestinations"/>); o losango vai ao centro da mais
    /// próxima do jogador. <c>null</c> ou vazia esconde.
    /// </summary>
    public void SetQuestObjective(IReadOnlyList<TileBounds>? areas)
    {
        if (SameAreas(_questGoalAreas, areas))
        {
            return;
        }

        _questGoalAreas.Clear();
        _questGoalAreas.AddRange(areas ?? []);
        QueueRedraw();
    }

    /// <summary>
    /// Troca os membros do grupo a desenhar (já escolhidos por
    /// <see cref="Valdren.Shared.Parties.PartyMapPoints"/>), com a posição em
    /// tiles com fração, como em <see cref="SetPlayerTile"/>. Só redesenha
    /// quando algum ponto muda de pixel na imagem detalhada.
    /// </summary>
    public void SetPartyMembers(IReadOnlyList<(int EntityId, Vector2 Tile)> members)
    {
        var ppt = ZoneView.MinimapCellsPerTile;
        var changed = members.Count != _partyTiles.Count;
        for (var i = 0; i < members.Count; i++)
        {
            var tile = members[i].Tile;
            if (i < _partyTiles.Count)
            {
                var old = _partyTiles[i];
                if (Mathf.FloorToInt(old.X * ppt) != Mathf.FloorToInt(tile.X * ppt)
                    || Mathf.FloorToInt(old.Y * ppt) != Mathf.FloorToInt(tile.Y * ppt))
                {
                    changed = true;
                }

                _partyTiles[i] = tile;
            }
            else
            {
                _partyTiles.Add(tile);
            }
        }

        if (_partyTiles.Count > members.Count)
        {
            _partyTiles.RemoveRange(members.Count, _partyTiles.Count - members.Count);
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
        if (SameAreas(_walkAreas, areas))
        {
            return;
        }

        _walkAreas.Clear();
        _walkAreas.AddRange(areas ?? []);
        QueueRedraw();
    }

    /// <summary>Tira a zona, os NPCs, os marcadores, os pontos <c>local</c>, os membros do grupo e os destinos.</summary>
    public void Clear()
    {
        Array.Fill(_levels, null);
        _mapSize = Vector2I.Zero;
        _zoneName = string.Empty;
        _playerTile = null;
        _playerKey = new Vector2I(int.MinValue, int.MinValue);
        _view.Center();
        _pressing = false;
        _dragging = false;
        _npcTiles.Clear();
        _questMarkers.Clear();
        _locals.Clear();
        _partyTiles.Clear();
        _walkAreas.Clear();
        _questGoalAreas.Clear();
        _renderedZoom = -1;
        QueueRedraw();
    }

    public override bool _HasPoint(Vector2 point)
    {
        if (_levels[0] is null)
        {
            return false;
        }

        if ((point - CircleCenter).Length() <= OuterRadius)
        {
            return true;
        }

        return ButtonAt(point) >= 0 || LocalRect(BaseLayout.ZoneBar).HasPoint(point);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_levels[0] is null)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp } wheelUp
                when InCircle(wheelUp.Position):
                if (_view.ZoomIn())
                {
                    ViewChanged();
                }

                AcceptEvent();
                break;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelDown } wheelDown
                when InCircle(wheelDown.Position):
                if (_view.ZoomOut())
                {
                    ViewChanged();
                }

                AcceptEvent();
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } left:
                HandleLeftButton(left);
                AcceptEvent();
                break;
            case InputEventMouseMotion motion:
                SetHoveredButton(ButtonAt(motion.Position));
                if (_pressing)
                {
                    HandleDrag(motion.Relative);
                    AcceptEvent();
                }

                break;
        }
    }

    private void HandleLeftButton(InputEventMouseButton left)
    {
        if (left.Pressed)
        {
            switch (ButtonAt(left.Position))
            {
                case 0:
                    if (_view.ZoomIn())
                    {
                        ViewChanged();
                    }

                    return;
                case 1:
                    if (_view.ZoomOut())
                    {
                        ViewChanged();
                    }

                    return;
                case 2:
                    _view.Center();
                    ViewChanged();
                    return;
            }

            if (InCircle(left.Position))
            {
                _pressing = true;
                _dragging = false;
                _dragTotal = Vector2.Zero;
            }

            return;
        }

        if (!_pressing)
        {
            return;
        }

        _pressing = false;
        if (_dragging)
        {
            _dragging = false;
            return;
        }

        var offset = left.Position - CircleCenter;
        if (_view.FromView(ToNumerics(offset), ToNumerics(_renderCenterTiles), MapRadius, _mapSize.X, _mapSize.Y) is { } tile)
        {
            TileClicked?.Invoke(new Vector2I(tile.X, tile.Y));
        }
    }

    private void HandleDrag(Vector2 relative)
    {
        _dragTotal += relative;
        if (!_dragging)
        {
            if (!MinimapView.IsDrag(ToNumerics(_dragTotal)))
            {
                return;
            }

            // Começou a arrastar: aplica o que já andou.
            _dragging = true;
            relative = _dragTotal;
        }

        _view.Pan(relative.X, relative.Y);
        _view.ClampOffset(ToNumerics(BaseTile()), _mapSize.X, _mapSize.Y);
        ViewChanged();
    }

    private void ViewChanged()
    {
        RefreshTexture();
        QueueRedraw();
    }

    private void SetHoveredButton(int button)
    {
        if (button != _hoveredButton)
        {
            _hoveredButton = button;
            MouseDefaultCursorShape = button >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
            QueueRedraw();
        }
    }

    // Jogador, ou o meio da zona quando ainda não há boneco.
    private Vector2 BaseTile() => _playerTile ?? new Vector2(_mapSize.X / 2f, _mapSize.Y / 2f);

    /// <summary>Refaz a textura do círculo só quando o centro (em pixels do nível) ou o zoom mudam.</summary>
    private void RefreshTexture()
    {
        if (_levels[_view.ZoomIndex] is not { } level || _texture is null)
        {
            return;
        }

        var ppt = _view.PixelsPerTile;
        var center = _view.ViewCenter(ToNumerics(BaseTile()), _mapSize.X, _mapSize.Y);
        var centerPx = new Vector2I(Mathf.RoundToInt(center.X * ppt), Mathf.RoundToInt(center.Y * ppt));
        _renderCenterTiles = new Vector2(centerPx.X / (float)ppt, centerPx.Y / (float)ppt);
        if (centerPx == _renderedCenter && _view.ZoomIndex == _renderedZoom)
        {
            return;
        }

        _renderedCenter = centerPx;
        _renderedZoom = _view.ZoomIndex;
        MinimapViewport.Render(
            level, centerPx.X, centerPx.Y, MinimapLayout.MapDiameter, OutsideColor.ToRgba32(), _circlePixels);
        for (var i = 0; i < _circlePixels.Length; i++)
        {
            var rgba = _circlePixels[i];
            _circleBytes[(i * 4) + 0] = (byte)(rgba >> 24);
            _circleBytes[(i * 4) + 1] = (byte)(rgba >> 16);
            _circleBytes[(i * 4) + 2] = (byte)(rgba >> 8);
            _circleBytes[(i * 4) + 3] = (byte)rgba;
        }

        _texture.Update(Image.CreateFromData(
            MinimapLayout.MapDiameter, MinimapLayout.MapDiameter, false, Image.Format.Rgba8, _circleBytes));
    }

    public override void _Draw()
    {
        if (_levels[0] is null || _texture is null)
        {
            return;
        }

        var font = GetThemeDefaultFont();
        DrawZoneBar(font);

        // Moldura: contorno escuro, anel marrom, o mapa e o filete bege por dentro.
        DrawCircle(CircleCenter, OuterRadius, FrameOutlineColor);
        DrawCircle(CircleCenter, OuterRadius - 1f, FrameColor);
        DrawTextureRect(
            _texture,
            new Rect2(CircleCenter - new Vector2(MapRadius, MapRadius), new Vector2(MinimapLayout.MapDiameter, MinimapLayout.MapDiameter)),
            tile: false);
        DrawArc(CircleCenter, MapRadius + 0.5f, 0f, Mathf.Tau, 96, FrameLightColor, 1f);

        DrawMarkers(font);

        DrawButton(0, _view.CanZoomIn);
        DrawButton(1, _view.CanZoomOut);
        DrawButton(2, enabled: true);
    }

    private void DrawZoneBar(Font? font)
    {
        var bar = LocalRect(BaseLayout.ZoneBar);
        DrawRect(bar, ZoneBarColor);
        DrawRect(new Rect2(bar.Position + new Vector2(0.5f, 0.5f), bar.Size - Vector2.One), FrameLightColor, filled: false, width: 1f);
        if (font is null || _zoneName.Length == 0)
        {
            return;
        }

        var ascent = font.GetAscent(ZoneNameFontSize);
        var descent = font.GetDescent(ZoneNameFontSize);
        var baseline = bar.Position.Y + ((bar.Size.Y + ascent - descent) / 2f);
        DrawString(
            font,
            new Vector2(bar.Position.X + 4f, baseline),
            _zoneName,
            HorizontalAlignment.Center,
            bar.Size.X - 8f,
            ZoneNameFontSize,
            ZoneNameColor);
    }

    private void DrawMarkers(Font? font)
    {
        var center = ToNumerics(_renderCenterTiles);
        var ppt = _view.PixelsPerTile;

        // Pontos local: quadrado vazado do tamanho do raio.
        foreach (var local in _locals)
        {
            var at = MapPoint(local.X, local.Y, center);
            if (at is not { } point)
            {
                continue;
            }

            var side = Mathf.Max(((2 * local.Radius) + 1) * ppt, MinLocalSize);
            var half = side / 2f;
            DrawRect(new Rect2(point.X - half + 0.5f, point.Y - half + 0.5f, side - 1, side - 1), LocalColor, filled: false, width: 1f);
        }

        // Destino da caminhada automática: ponto no tile, quadrado vazado na área.
        foreach (var area in _walkAreas)
        {
            var areaCenter = MinimapGeometry.AreaCenter(area);
            var offset = _view.ToView(areaCenter, center);
            if (!MinimapView.IsInside(offset, MapRadius))
            {
                continue;
            }

            var point = CircleCenter + ToGodot(offset);
            if (area.MinX == area.MaxX && area.MinY == area.MaxY)
            {
                var walkHalf = WalkDotSize / 2f;
                DrawRect(new Rect2(point.X - walkHalf, point.Y - walkHalf, WalkDotSize, WalkDotSize), WalkDestinationColor);
                continue;
            }

            var size = new Vector2((area.MaxX - area.MinX + 1) * ppt, (area.MaxY - area.MinY + 1) * ppt);
            DrawRect(new Rect2(point - (size / 2f) + new Vector2(0.5f, 0.5f), size - Vector2.One), WalkDestinationColor, filled: false, width: 1f);
        }

        // NPCs da zona: ponto com contorno escuro, só dentro do círculo.
        var npcHalf = NpcDotSize / 2f;
        foreach (var tile in _npcTiles)
        {
            if (MapPoint(tile.X, tile.Y, center) is not { } point)
            {
                continue;
            }

            DrawRect(new Rect2(point.X - npcHalf - 1, point.Y - npcHalf - 1, NpcDotSize + 2, NpcDotSize + 2), NpcOutlineColor);
            DrawRect(new Rect2(point.X - npcHalf, point.Y - npcHalf, NpcDotSize, NpcDotSize), NpcColor);
        }

        // Marcadores recebidos ("!" e "?"), logo acima do ponto do NPC.
        foreach (var (tile, marker) in _questMarkers)
        {
            var text = QuestTexts.Marker(marker);
            if (text.Length == 0 || font is null || MapPoint(tile.X, tile.Y, center) is not { } point)
            {
                continue;
            }

            const float boxWidth = 12f;
            DrawString(
                font,
                new Vector2(point.X - (boxWidth / 2f), point.Y - npcHalf - 2),
                text,
                HorizontalAlignment.Center,
                boxWidth,
                QuestMarkerFontSize,
                QuestMarkerColor);
        }

        // Membros do grupo na zona: ponto com contorno escuro, só dentro do círculo.
        var partyHalf = PartyDotSize / 2f;
        foreach (var memberTile in _partyTiles)
        {
            var offset = _view.ToView(ToNumerics(memberTile), center);
            if (!MinimapView.IsInside(offset, MapRadius - partyHalf))
            {
                continue;
            }

            var point = CircleCenter + ToGodot(offset);
            DrawRect(new Rect2(point.X - partyHalf - 1, point.Y - partyHalf - 1, PartyDotSize + 2, PartyDotSize + 2), PartyOutlineColor);
            DrawRect(new Rect2(point.X - partyHalf, point.Y - partyHalf, PartyDotSize, PartyDotSize), PartyColor);
        }

        // Objetivo da missão atual: losango, preso à borda quando está fora.
        if (_playerTile is { } player
            && MinimapGeometry.NearestAreaCenter(_questGoalAreas, ToNumerics(player)) is { } goal)
        {
            var offset = MinimapView.ClampToCircle(_view.ToView(goal, center), MapRadius - (QuestGoalSize / 2f) - 1f);
            DrawDiamond(CircleCenter + ToGodot(offset));
        }

        // Seta do jogador, presa à borda quando o deslocamento o tira da vista.
        if (_playerTile is { } self)
        {
            var offset = MinimapView.ClampToCircle(_view.ToView(ToNumerics(self), center), MapRadius - (ArrowSize / 2f) - 1f);
            var at = CircleCenter + ToGodot(offset);
            var vertices = MinimapGeometry.Arrow(_facing, ArrowSize);
            var points = new Vector2[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                points[i] = at + ToGodot(vertices[i]);
            }

            DrawColoredPolygon(points, MarkerColor);
            DrawPolyline([points[0], points[1], points[2], points[0]], MarkerOutlineColor, 1f);
        }
    }

    private void DrawDiamond(Vector2 at)
    {
        var h = QuestGoalSize / 2f;
        Vector2[] points = [at + new Vector2(0f, -h), at + new Vector2(h, 0f), at + new Vector2(0f, h), at + new Vector2(-h, 0f)];
        DrawColoredPolygon(points, QuestGoalColor);
        DrawPolyline([points[0], points[1], points[2], points[3], points[0]], QuestGoalOutlineColor, 1f);
    }

    private void DrawButton(int index, bool enabled)
    {
        var rect = LocalRect(ButtonRect(index));
        var center = rect.GetCenter();
        var radius = MinimapLayout.ButtonSize / 2f;
        DrawCircle(center, radius, FrameOutlineColor);
        DrawCircle(center, radius - 1f, _hoveredButton == index && enabled ? ButtonHoverColor : ButtonColor);
        DrawArc(center, radius - 1.5f, 0f, Mathf.Tau, 32, FrameLightColor, 1f);

        var glyph = enabled ? ButtonGlyphColor : ButtonDisabledGlyphColor;
        const float arm = 4f;
        switch (index)
        {
            case 0:
                DrawLine(center - new Vector2(arm, 0f), center + new Vector2(arm, 0f), glyph, 2f);
                DrawLine(center - new Vector2(0f, arm), center + new Vector2(0f, arm), glyph, 2f);
                break;
            case 1:
                DrawLine(center - new Vector2(arm, 0f), center + new Vector2(arm, 0f), glyph, 2f);
                break;
            default:
                // Mira: círculo com cruz.
                DrawArc(center, 3.5f, 0f, Mathf.Tau, 16, glyph, 1f);
                DrawLine(center - new Vector2(arm + 1f, 0f), center + new Vector2(arm + 1f, 0f), glyph, 1f);
                DrawLine(center - new Vector2(0f, arm + 1f), center + new Vector2(0f, arm + 1f), glyph, 1f);
                break;
        }
    }

    // Ponto do centro do tile em coordenadas do nó, ou null fora do círculo.
    private Vector2? MapPoint(int tileX, int tileY, NVector2 center)
    {
        var offset = _view.ToView(tileX, tileY, center);
        return MinimapView.IsInside(offset, MapRadius - 2f) ? CircleCenter + ToGodot(offset) : null;
    }

    private static LayoutRect ButtonRect(int index) => index switch
    {
        0 => BaseLayout.ButtonZoomIn,
        1 => BaseLayout.ButtonZoomOut,
        _ => BaseLayout.ButtonCenter,
    };

    // Botão sob o ponto (0 zoom +, 1 zoom −, 2 centralizar) ou -1.
    private static int ButtonAt(Vector2 point)
    {
        for (var i = 0; i < 3; i++)
        {
            var rect = LocalRect(ButtonRect(i));
            if ((point - rect.GetCenter()).Length() <= MinimapLayout.ButtonSize / 2f)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool InCircle(Vector2 point) =>
        ButtonAt(point) < 0 && MinimapView.IsInside(ToNumerics(point - CircleCenter), MapRadius);

    private static Rect2 LocalRect(LayoutRect rect) =>
        new(rect.X - BaseLayout.Map.X, rect.Y - BaseLayout.Map.Y, rect.Width, rect.Height);

    private static bool SameAreas(List<TileBounds> current, IReadOnlyList<TileBounds>? next)
    {
        var other = next ?? [];
        if (other.Count != current.Count)
        {
            return false;
        }

        for (var i = 0; i < other.Count; i++)
        {
            if (other[i] != current[i])
            {
                return false;
            }
        }

        return true;
    }

    private static NVector2 ToNumerics(Vector2 v) => new(v.X, v.Y);

    private static Vector2 ToGodot(NVector2 v) => new(v.X, v.Y);
}
