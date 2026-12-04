using Valdren.Shared.ActionBar;

namespace Valdren.Shared.Interface;

/// <summary>
/// Posições do minimapa redondo e do painel da missão atual numa viewport,
/// presas ao canto inferior direito (#234; ver <c>docs/tecnico/minimapa.md</c>).
/// Na base 960×540: coluna em x 792..952 com base em y 532; barra do nome em
/// x 802..942, y 304..324; círculo em x 802..942, y 328..468, centro em
/// (872, 398); botões de 20 px sobre a borda do círculo, a 150°, 180° e 210°;
/// missão atual em x 792..952, y 472..532. Valores PROVISÓRIOS.
/// </summary>
public sealed class MinimapLayout
{
    /// <summary>PROVISÓRIO: margem até a borda direita e a de baixo da tela.</summary>
    public const int Margin = 8;

    /// <summary>PROVISÓRIO: largura da coluna do minimapa (e do painel da missão).</summary>
    public const int ColumnWidth = 160;

    /// <summary>PROVISÓRIO: diâmetro do mapa dentro da moldura.</summary>
    public const int MapDiameter = 128;

    /// <summary>PROVISÓRIO: largura da moldura em volta do mapa.</summary>
    public const int FrameWidth = 6;

    /// <summary>Diâmetro externo do círculo, com a moldura (140).</summary>
    public const int OuterDiameter = MapDiameter + (2 * FrameWidth);

    /// <summary>PROVISÓRIO: largura da barra do nome da zona.</summary>
    public const int ZoneBarWidth = 140;

    /// <summary>PROVISÓRIO: altura da barra do nome da zona.</summary>
    public const int ZoneBarHeight = 20;

    /// <summary>PROVISÓRIO: folga entre a barra do nome e o círculo, e entre o círculo e a missão atual.</summary>
    public const int Gap = 4;

    /// <summary>PROVISÓRIO: altura do painel da missão atual.</summary>
    public const int QuestPanelHeight = 60;

    /// <summary>PROVISÓRIO: lado (diâmetro) de um botão redondo.</summary>
    public const int ButtonSize = 20;

    /// <summary>
    /// PROVISÓRIO: distância do centro do círculo ao centro dos botões (a borda
    /// externa da moldura, 70).
    /// </summary>
    public const int ButtonOrbit = OuterDiameter / 2;

    /// <summary>PROVISÓRIO: ângulo do botão zoom +, em graus a partir do leste, anti-horário.</summary>
    public const double ZoomInAngle = 150;

    /// <summary>PROVISÓRIO: ângulo do botão zoom −.</summary>
    public const double ZoomOutAngle = 180;

    /// <summary>PROVISÓRIO: ângulo do botão centralizar.</summary>
    public const double CenterAngle = 210;

    private MinimapLayout(int width, int height)
    {
        var right = width - Margin;
        var bottom = height - Margin;
        var columnLeft = right - ColumnWidth;

        QuestPanel = new LayoutRect(columnLeft, bottom - QuestPanelHeight, ColumnWidth, QuestPanelHeight);

        var circleLeft = columnLeft + ((ColumnWidth - OuterDiameter) / 2);
        var circleTop = QuestPanel.Y - Gap - OuterDiameter;
        Circle = new LayoutRect(circleLeft, circleTop, OuterDiameter, OuterDiameter);
        CenterX = circleLeft + (OuterDiameter / 2);
        CenterY = circleTop + (OuterDiameter / 2);

        ZoneBar = new LayoutRect(
            CenterX - (ZoneBarWidth / 2), circleTop - Gap - ZoneBarHeight, ZoneBarWidth, ZoneBarHeight);

        ButtonZoomIn = Button(ZoomInAngle);
        ButtonZoomOut = Button(ZoomOutAngle);
        ButtonCenter = Button(CenterAngle);

        var parts = new[] { ZoneBar, Circle, ButtonZoomIn, ButtonZoomOut, ButtonCenter };
        var minX = parts.Min(p => p.X);
        var minY = parts.Min(p => p.Y);
        Map = new LayoutRect(minX, minY, parts.Max(p => p.Right) - minX, parts.Max(p => p.Bottom) - minY);
    }

    /// <summary>Barra do nome da zona, centrada sobre o círculo.</summary>
    public LayoutRect ZoneBar { get; }

    /// <summary>Quadrado do círculo, com a moldura.</summary>
    public LayoutRect Circle { get; }

    /// <summary>Centro do círculo em x.</summary>
    public int CenterX { get; }

    /// <summary>Centro do círculo em y.</summary>
    public int CenterY { get; }

    /// <summary>Botão zoom +.</summary>
    public LayoutRect ButtonZoomIn { get; }

    /// <summary>Botão zoom −.</summary>
    public LayoutRect ButtonZoomOut { get; }

    /// <summary>Botão centralizar.</summary>
    public LayoutRect ButtonCenter { get; }

    /// <summary>Painel da missão atual, logo abaixo do círculo.</summary>
    public LayoutRect QuestPanel { get; }

    /// <summary>Menor retângulo com a barra do nome, o círculo e os botões (o nó do minimapa).</summary>
    public LayoutRect Map { get; }

    /// <summary>As peças do minimapa e o painel da missão, para conferir sobreposição.</summary>
    public IReadOnlyList<LayoutRect> Parts => [ZoneBar, Circle, ButtonZoomIn, ButtonZoomOut, ButtonCenter, QuestPanel];

    /// <summary>Layout para a viewport de <paramref name="width"/> × <paramref name="height"/>.</summary>
    public static MinimapLayout For(int width, int height) => new(width, height);

    private LayoutRect Button(double angle)
    {
        var offset = MinimapGeometry.PointOnCircle(angle, ButtonOrbit);
        var x = (int)Math.Round(CenterX + offset.X) - (ButtonSize / 2);
        var y = (int)Math.Round(CenterY + offset.Y) - (ButtonSize / 2);
        return new LayoutRect(x, y, ButtonSize, ButtonSize);
    }
}
