namespace Valdren.Shared.Appearance;

/// <summary>
/// Um quadro a desenhar de uma folha: coluna e linha, o retângulo de origem
/// na imagem e o deslocamento do quadro em relação ao quadro de 64.
/// </summary>
/// <param name="Column">Coluna (quadro) na folha.</param>
/// <param name="Row">Linha na folha.</param>
/// <param name="SourceX">X do retângulo de origem, em pixels.</param>
/// <param name="SourceY">Y do retângulo de origem, em pixels.</param>
/// <param name="Size">Lado do retângulo de origem, em pixels.</param>
/// <param name="Offset">Deslocamento nos dois eixos (0 no quadro de 64; negativo no quadro grande, centrado).</param>
public readonly record struct AnimationFrame(int Column, int Row, int SourceX, int SourceY, int Size, int Offset);

/// <summary>
/// Quadro de cada animação por direção e tempo (lógica pura, o cliente só desenha). Todas as camadas
/// do boneco usam o mesmo tempo, então ficam sincronizadas. Tempos em
/// <see cref="CharacterAnimations"/> (PROVISÓRIOS).
/// </summary>
public static class CharacterAnimator
{
    /// <summary>
    /// Coluna dos pés no quadro de 64, em pixels: fica no centro do tile.
    /// PROVISÓRIO (conferir no teste manual).
    /// </summary>
    public const int FootAnchorX = 32;

    /// <summary>
    /// Linha dos pés no quadro de 64, em pixels: fica no centro do tile.
    /// PROVISÓRIO (conferir no teste manual).
    /// </summary>
    public const int FootAnchorY = 60;

    /// <summary>
    /// Altura do alto da cabeça acima dos pés, em pixels, para o nome e os
    /// números de dano. PROVISÓRIO (a cabeça LPC começa perto da linha 14 do quadro).
    /// </summary>
    public const int HeadTopAboveFeet = 46;

    /// <summary>
    /// O quadro da animação na direção, depois de <paramref name="elapsedMs"/>
    /// milissegundos desde o começo dela. Parado: quadro 0 da <c>walk</c>.
    /// Andar: quadros 1 em diante da <c>walk</c>, em laço. Reação ao dano: os
    /// primeiros quadros da <c>hurt</c>. Morte, ataques e skill: uma vez,
    /// parando no último quadro. Sentado: quadro fixo
    /// <see cref="CharacterAnimations.SitFrame"/> da <c>sit</c>, sem tempo.
    /// Folha de uma linha usa sempre a linha 0.
    /// </summary>
    /// <param name="animation">Animação.</param>
    /// <param name="facing">Direção.</param>
    /// <param name="elapsedMs">Tempo desde o começo da animação; negativo conta como 0.</param>
    /// <param name="sheet">Folha da camada para a animação.</param>
    public static AnimationFrame FrameFor(CharacterAnimation animation, SpriteFacing facing, double elapsedMs, LpcSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var elapsed = Math.Max(0, elapsedMs);
        var last = Math.Max(0, sheet.Frames - 1);

        int column;
        switch (animation)
        {
            case CharacterAnimation.Idle:
                column = 0;
                break;
            case CharacterAnimation.Walk:
                var steps = Math.Max(1, sheet.Frames - 1);
                column = 1 + (int)(Math.Floor(elapsed / CharacterAnimations.WalkFrameMs) % steps);
                break;
            case CharacterAnimation.Hurt:
                column = (int)Math.Min(
                    Math.Floor(elapsed / CharacterAnimations.HurtFrameMs), CharacterAnimations.HurtReactionFrames - 1);
                break;
            case CharacterAnimation.Die:
                column = (int)Math.Min(Math.Floor(elapsed / CharacterAnimations.HurtFrameMs), last);
                break;
            case CharacterAnimation.Sit:
                column = CharacterAnimations.SitFrame;
                break;
            default:
                column = (int)Math.Min(Math.Floor(elapsed / CharacterAnimations.AttackFrameMs), last);
                break;
        }

        column = Math.Min(column, last);
        var row = sheet.Rows == 1 ? 0 : Math.Min((int)facing, sheet.Rows - 1);
        return new AnimationFrame(
            column, row, column * sheet.FrameSize, row * sheet.FrameSize, sheet.FrameSize, sheet.Offset);
    }

    /// <summary>
    /// Se a animação que toca uma vez já terminou depois de
    /// <paramref name="elapsedMs"/>; parado, andar, sentado e morte nunca terminam.
    /// </summary>
    public static bool IsFinished(CharacterAnimation animation, double elapsedMs) =>
        CharacterAnimations.DurationMs(animation) is { } duration && elapsedMs >= duration;
}
