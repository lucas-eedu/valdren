namespace Valdren.Shared.ActionBar;

/// <summary>Retângulo em pixels da viewport (x da esquerda, y de cima).</summary>
/// <param name="X">Borda esquerda.</param>
/// <param name="Y">Borda de cima.</param>
/// <param name="Width">Largura.</param>
/// <param name="Height">Altura.</param>
public readonly record struct LayoutRect(int X, int Y, int Width, int Height)
{
    /// <summary>Borda direita (exclusiva).</summary>
    public int Right => X + Width;

    /// <summary>Borda de baixo (exclusiva).</summary>
    public int Bottom => Y + Height;

    /// <summary>Se os dois retângulos têm área em comum (encostar não conta).</summary>
    public bool Intersects(LayoutRect other) =>
        X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    /// <summary>Se o retângulo está inteiro dentro da área de <paramref name="width"/> × <paramref name="height"/>.</summary>
    public bool IsInside(int width, int height) => X >= 0 && Y >= 0 && Right <= width && Bottom <= height;
}

/// <summary>
/// Posições do HUD da barra de ação numa viewport, presas ao centro inferior
/// (ver <c>docs/tecnico/barra-de-acao.md</c>). Na base 960×540: barra em
/// x 248..712, y 466..532; vida em x 248..450 e mana em x 510..712, y
/// 448..462; buffs em x 510..712, y 414..444; avisos em x 400..712, y
/// 384..406 e 360..382; diálogo em x 396..784 (preso à esquerda, à direita
/// do chat), base em y 410, crescendo para cima. Valores PROVISÓRIOS.
/// </summary>
public sealed class ActionBarLayout
{
    /// <summary>PROVISÓRIO: lado de um espaço.</summary>
    public const int SlotSize = 32;

    /// <summary>PROVISÓRIO: folga entre os espaços.</summary>
    public const int SlotGap = 2;

    /// <summary>Espaços por fileira de cada bloco.</summary>
    public const int Columns = 6;

    /// <summary>PROVISÓRIO: lado do espaço central (nível).</summary>
    public const int CenterSize = 44;

    /// <summary>PROVISÓRIO: folga entre os blocos e o espaço central.</summary>
    public const int BlockGap = 8;

    /// <summary>PROVISÓRIO: margem da barra até a borda de baixo.</summary>
    public const int BottomMargin = 8;

    /// <summary>PROVISÓRIO: altura das barras de vida e mana.</summary>
    public const int ResourceBarHeight = 14;

    /// <summary>PROVISÓRIO: folga entre as barras de vida e mana e os blocos.</summary>
    public const int ResourceBarGap = 4;

    /// <summary>PROVISÓRIO: lado do ícone de buff.</summary>
    public const int BuffIconSize = 20;

    /// <summary>PROVISÓRIO: altura da fileira de buffs (ícone e tempo embaixo).</summary>
    public const int BuffRowHeight = 30;

    /// <summary>PROVISÓRIO: folga entre a fileira de buffs e a barra de mana.</summary>
    public const int BuffRowGap = 4;

    /// <summary>PROVISÓRIO: altura de uma linha de aviso curto.</summary>
    public const int NoticeHeight = 22;

    /// <summary>PROVISÓRIO: largura das linhas de aviso curto (presas à direita da barra).</summary>
    public const int NoticeWidth = 312;

    /// <summary>PROVISÓRIO: folga entre os avisos e a fileira de buffs, e entre as duas linhas.</summary>
    public const int NoticeGap = 8;

    /// <summary>PROVISÓRIO: folga entre a base do diálogo e a fileira de buffs.</summary>
    public const int DialogGap = 4;

    /// <summary>
    /// PROVISÓRIO (#240): borda esquerda da janela de diálogo, presa à
    /// esquerda da tela (borda direita do chat, x 388, mais folga de 8).
    /// </summary>
    public const int DialogLeft = 396;

    /// <summary>
    /// PROVISÓRIO (#240): largura da janela de diálogo (termina em x 784,
    /// 8 antes dos botões do minimapa, em x 792).
    /// </summary>
    public const int DialogWidth = 388;

    /// <summary>Largura de um bloco de 6 × 2 espaços (202).</summary>
    public const int BlockWidth = Columns * SlotSize + (Columns - 1) * SlotGap;

    /// <summary>Altura de um bloco de 6 × 2 espaços (66).</summary>
    public const int BlockHeight = 2 * SlotSize + SlotGap;

    /// <summary>Largura da barra inteira (464).</summary>
    public const int BarWidth = 2 * BlockWidth + 2 * BlockGap + CenterSize;

    private ActionBarLayout(int width, int height)
    {
        var left = (width - BarWidth) / 2;
        var top = height - BottomMargin - BlockHeight;
        Bar = new LayoutRect(left, top, BarWidth, BlockHeight);
        LeftBlock = new LayoutRect(left, top, BlockWidth, BlockHeight);
        Center = new LayoutRect(left + BlockWidth + BlockGap, top + (BlockHeight - CenterSize) / 2, CenterSize, CenterSize);
        RightBlock = new LayoutRect(Center.Right + BlockGap, top, BlockWidth, BlockHeight);

        var barsTop = top - ResourceBarGap - ResourceBarHeight;
        HpBar = new LayoutRect(LeftBlock.X, barsTop, BlockWidth, ResourceBarHeight);
        MpBar = new LayoutRect(RightBlock.X, barsTop, BlockWidth, ResourceBarHeight);
        BuffRow = new LayoutRect(RightBlock.X, barsTop - BuffRowGap - BuffRowHeight, BlockWidth, BuffRowHeight);

        var noticeX = Bar.Right - NoticeWidth;
        Notice1 = new LayoutRect(noticeX, BuffRow.Y - NoticeGap - NoticeHeight, NoticeWidth, NoticeHeight);
        Notice2 = new LayoutRect(noticeX, Notice1.Y - 2 - NoticeHeight, NoticeWidth, NoticeHeight);
        DialogBottom = BuffRow.Y - DialogGap;
    }

    /// <summary>A barra inteira (os dois blocos e o espaço central).</summary>
    public LayoutRect Bar { get; }

    /// <summary>Bloco esquerdo (espaços 0 a 11).</summary>
    public LayoutRect LeftBlock { get; }

    /// <summary>Bloco direito (espaços 12 a 23).</summary>
    public LayoutRect RightBlock { get; }

    /// <summary>Espaço central, só de exibição (nível).</summary>
    public LayoutRect Center { get; }

    /// <summary>Barra de vida, acima do bloco esquerdo.</summary>
    public LayoutRect HpBar { get; }

    /// <summary>Barra de mana, acima do bloco direito.</summary>
    public LayoutRect MpBar { get; }

    /// <summary>Fileira de buffs, acima da mana.</summary>
    public LayoutRect BuffRow { get; }

    /// <summary>Primeira linha de aviso curto (a de baixo).</summary>
    public LayoutRect Notice1 { get; }

    /// <summary>Segunda linha de aviso curto (a de cima).</summary>
    public LayoutRect Notice2 { get; }

    /// <summary>Base (y de baixo) da janela de diálogo.</summary>
    public int DialogBottom { get; }

    /// <summary>Layout para a viewport de <paramref name="width"/> × <paramref name="height"/>.</summary>
    public static ActionBarLayout For(int width, int height) => new(width, height);

    /// <summary>
    /// Retângulo da janela de diálogo com <paramref name="height"/> de altura:
    /// x <see cref="DialogLeft"/> com <see cref="DialogWidth"/> de largura,
    /// base em <see cref="DialogBottom"/>, crescendo para cima.
    /// </summary>
    public LayoutRect DialogRect(int height) => new(DialogLeft, DialogBottom - height, DialogWidth, height);

    /// <summary>Retângulo do espaço (0 a 23); vazio (0 × 0) fora da barra.</summary>
    public LayoutRect SlotRect(int slot)
    {
        if (!ActionBar.IsValidSlot(slot))
        {
            return default;
        }

        var block = slot < 12 ? LeftBlock : RightBlock;
        var inBlock = slot % 12;
        var row = inBlock / Columns;
        var column = inBlock % Columns;
        return new LayoutRect(
            block.X + column * (SlotSize + SlotGap),
            block.Y + row * (SlotSize + SlotGap),
            SlotSize,
            SlotSize);
    }

    /// <summary>Retângulo do ícone de buff na posição (0 em diante, da esquerda).</summary>
    public LayoutRect BuffIconRect(int index) =>
        new(BuffRow.X + index * (BuffIconSize + SlotGap), BuffRow.Y, BuffIconSize, BuffIconSize);

    /// <summary>PROVISÓRIO: quantos ícones de buff cabem antes do "+N".</summary>
    public const int MaxVisibleBuffs = 9;
}
