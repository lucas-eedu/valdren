using Godot;

namespace Valdren.Client;

/// <summary>
/// Boneco provisório de qualquer entidade: um círculo de cor sólida, menor que
/// o tile, com o nome acima. O próprio jogador tem outra cor e um contorno.
/// Desenhado em código, sem nenhum arquivo de imagem; sai quando a arte dos
/// personagens entrar.
/// </summary>
public partial class PlaceholderAvatar : Node2D
{
    /// <summary>Cor provisória dos outros jogadores.</summary>
    public static readonly Color OtherColor = new(0.85f, 0.25f, 0.20f);

    /// <summary>Cor provisória do próprio jogador.</summary>
    public static readonly Color SelfColor = new(0.20f, 0.45f, 0.90f);

    /// <summary>Cor do contorno do próprio jogador.</summary>
    public static readonly Color SelfOutlineColor = new(1f, 0.95f, 0.40f);

    /// <summary>Raio do círculo em pixels, menor que meio tile.</summary>
    public const float Radius = ZoneView.TileSize * 0.375f;

    private Label? _nameLabel;
    private Vector2 _from;
    private Vector2 _to;
    private double _stepElapsed;
    private double _stepDuration;

    /// <summary>Id da entidade no servidor.</summary>
    public int EntityId { get; private set; }

    /// <summary>Se o boneco é do próprio jogador.</summary>
    public bool IsSelf { get; private set; }

    /// <summary>Coluna do tile atual (ou de destino, durante um passo).</summary>
    public int TileX { get; private set; }

    /// <summary>Linha do tile atual (ou de destino, durante um passo).</summary>
    public int TileY { get; private set; }

    /// <summary>Prepara o boneco antes de entrar na árvore.</summary>
    public void Setup(int entityId, string name, bool isSelf, int tileX, int tileY)
    {
        EntityId = entityId;
        IsSelf = isSelf;
        Name = $"Avatar{entityId}";

        _nameLabel = new Label
        {
            Text = name,
            HorizontalAlignment = HorizontalAlignment.Center,
            Size = new Vector2(ZoneView.TileSize * 4, 0),
        };
        _nameLabel.Position = new Vector2(-_nameLabel.Size.X / 2f, -Radius - 28f);
        if (isSelf)
        {
            _nameLabel.AddThemeColorOverride("font_color", SelfOutlineColor);
        }

        AddChild(_nameLabel);
        PlaceAt(tileX, tileY);
    }

    /// <summary>Posiciona direto no tile, sem animação.</summary>
    public void PlaceAt(int tileX, int tileY)
    {
        TileX = tileX;
        TileY = tileY;
        _to = TileCenter(tileX, tileY);
        _from = _to;
        _stepDuration = 0;
        _stepElapsed = 0;
        Position = _to;
    }

    /// <summary>
    /// Começa a andar da posição atual até o centro do tile de destino, em
    /// linha reta, durante <paramref name="durationMs"/> milissegundos.
    /// </summary>
    public void MoveTo(int tileX, int tileY, int durationMs)
    {
        if (durationMs <= 0)
        {
            PlaceAt(tileX, tileY);
            return;
        }

        TileX = tileX;
        TileY = tileY;
        _from = Position;
        _to = TileCenter(tileX, tileY);
        _stepDuration = durationMs / 1000.0;
        _stepElapsed = 0;
    }

    public override void _Process(double delta)
    {
        if (_stepDuration <= 0)
        {
            return;
        }

        _stepElapsed += delta;
        var t = Math.Min(_stepElapsed / _stepDuration, 1.0);
        Position = _from.Lerp(_to, (float)t);
        if (t >= 1.0)
        {
            _stepDuration = 0;
        }
    }

    public override void _Draw()
    {
        DrawCircle(Vector2.Zero, Radius, IsSelf ? SelfColor : OtherColor);
        if (IsSelf)
        {
            DrawArc(Vector2.Zero, Radius, 0f, Mathf.Tau, 32, SelfOutlineColor, 4f);
        }
    }

    private static Vector2 TileCenter(int tileX, int tileY) => new(
        (tileX * ZoneView.TileSize) + (ZoneView.TileSize / 2f),
        (tileY * ZoneView.TileSize) + (ZoneView.TileSize / 2f));
}
