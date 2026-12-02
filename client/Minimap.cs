using Godot;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Minimapa básico, no canto superior direito da janela: o terreno da zona
/// (livre e bloqueado, pela camada <c>colisao</c>), as saídas destacadas e a
/// posição do próprio jogador. A imagem tem 1 pixel por tile e é desenhada com
/// filtro nearest, ampliada por um fator inteiro.
/// </summary>
/// <remarks>
/// Fora do escopo desta versão: membros do grupo (marco 7), NPCs e seus
/// marcadores (tarefa 6.4), outros jogadores e PK (depois do nível 30). O
/// minimapa não mostra nenhum deles.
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

    /// <summary>Contorno do minimapa. PROVISÓRIO: preto translúcido, 1 px.</summary>
    public static readonly Color BorderColor = new(0f, 0f, 0f, 0.6f);

    /// <summary>Cor do marcador do jogador (<see cref="EntityAvatar.SelfColor"/>). PROVISÓRIO.</summary>
    public static readonly Color MarkerColor = EntityAvatar.SelfColor;

    /// <summary>Contorno claro do marcador do jogador. PROVISÓRIO.</summary>
    public static readonly Color MarkerOutlineColor = EntityAvatar.SelfOutlineColor;

    private ImageTexture? _texture;
    private Vector2I _mapSize;
    private Vector2I? _markerPixel;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    /// <summary>
    /// Refaz o minimapa para a zona: monta a imagem de 1 pixel por tile com as
    /// cores da classificação e ajusta o tamanho e a posição no canto.
    /// </summary>
    public void SetZone(ZoneMap map)
    {
        var minimap = ZoneMinimap.FromMap(map);
        var data = new byte[minimap.Width * minimap.Height * 4];
        for (var i = 0; i < minimap.Cells.Count; i++)
        {
            var color = minimap.Cells[i] switch
            {
                MinimapCell.Exit => ExitColor,
                MinimapCell.Blocked => BlockedColor,
                _ => FreeColor,
            };

            data[(i * 4) + 0] = (byte)color.R8;
            data[(i * 4) + 1] = (byte)color.G8;
            data[(i * 4) + 2] = (byte)color.B8;
            data[(i * 4) + 3] = (byte)color.A8;
        }

        var image = Image.CreateFromData(minimap.Width, minimap.Height, false, Image.Format.Rgba8, data);
        _texture = ImageTexture.CreateFromImage(image);
        _mapSize = new Vector2I(minimap.Width, minimap.Height);
        _markerPixel = null;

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

    /// <summary>Tira a zona e o marcador.</summary>
    public void Clear()
    {
        _texture = null;
        _mapSize = Vector2I.Zero;
        _markerPixel = null;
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

        if (_markerPixel is { } pixel)
        {
            var half = MarkerSize / 2;
            var clamped = new Vector2I(Mathf.Clamp(pixel.X, 0, size.X - 1), Mathf.Clamp(pixel.Y, 0, size.Y - 1));
            DrawRect(new Rect2(clamped.X - half - 1, clamped.Y - half - 1, MarkerSize + 2, MarkerSize + 2), MarkerOutlineColor);
            DrawRect(new Rect2(clamped.X - half, clamped.Y - half, MarkerSize, MarkerSize), MarkerColor);
        }
    }
}
