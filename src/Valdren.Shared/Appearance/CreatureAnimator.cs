namespace Valdren.Shared.Appearance;

/// <summary>
/// Um quadro a desenhar de uma criatura: a imagem, o retângulo de origem, o
/// espelho e onde fica o canto de cima à esquerda do quadro em relação aos
/// pés (a origem do nó, no centro do tile).
/// </summary>
/// <param name="Path">Caminho relativo a <c>client/assets/provisorio/criaturas/</c>.</param>
/// <param name="Column">Quadro na faixa.</param>
/// <param name="SourceX">X do retângulo de origem, em pixels.</param>
/// <param name="SourceY">Y do retângulo de origem, em pixels.</param>
/// <param name="Width">Largura do retângulo de origem, em pixels.</param>
/// <param name="Height">Altura do retângulo de origem, em pixels.</param>
/// <param name="FlipH">Se o quadro é espelhado na horizontal.</param>
/// <param name="OffsetX">X do canto do quadro em relação aos pés (negativo: à esquerda).</param>
/// <param name="OffsetY">Y do canto do quadro em relação aos pés (negativo: acima).</param>
public readonly record struct CreatureFrame(
    string Path, int Column, int SourceX, int SourceY, int Width, int Height, bool FlipH, int OffsetX, int OffsetY);

/// <summary>
/// Quadro de cada animação de criatura por direção e tempo (lógica pura, o
/// cliente só desenha). Os tempos são os do boneco em camadas
/// (<see cref="CharacterAnimations"/>, PROVISÓRIOS): andar em laço com
/// <see cref="CharacterAnimations.WalkFrameMs"/>; ataque uma vez com
/// <see cref="CharacterAnimations.AttackFrameMs"/>, parando no último quadro;
/// morte uma vez com <see cref="CharacterAnimations.HurtFrameMs"/>, parando no
/// último quadro; parado, o quadro 0.
/// </summary>
public static class CreatureAnimator
{
    /// <summary>
    /// O quadro da animação na direção, depois de <paramref name="elapsedMs"/>
    /// milissegundos desde o começo dela; <c>null</c> quando a criatura não tem
    /// a animação nessa direção (por exemplo a morte do coelho).
    /// </summary>
    /// <param name="sheet">Folha da criatura.</param>
    /// <param name="animation">Animação.</param>
    /// <param name="facing">Direção.</param>
    /// <param name="elapsedMs">Tempo desde o começo da animação; negativo conta como 0.</param>
    public static CreatureFrame? FrameFor(
        CreatureSheet sheet, CreatureAnimation animation, SpriteFacing facing, double elapsedMs)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (sheet.StripFor(animation, facing) is not { } strip)
        {
            return null;
        }

        var elapsed = Math.Max(0, elapsedMs);
        var frames = Math.Max(1, strip.Frames);
        var last = frames - 1;
        var column = animation switch
        {
            CreatureAnimation.Idle => 0,
            CreatureAnimation.Walk => (int)(Math.Floor(elapsed / CharacterAnimations.WalkFrameMs) % frames),
            CreatureAnimation.Attack => (int)Math.Min(Math.Floor(elapsed / CharacterAnimations.AttackFrameMs), last),
            _ => (int)Math.Min(Math.Floor(elapsed / CharacterAnimations.HurtFrameMs), last),
        };

        var footX = strip.FlipH ? strip.FrameWidth - strip.FootX : strip.FootX;
        return new CreatureFrame(
            strip.Path,
            column,
            strip.X + (column * strip.FrameWidth),
            strip.Y,
            strip.FrameWidth,
            strip.FrameHeight,
            strip.FlipH,
            -footX,
            -strip.FootY);
    }

    /// <summary>
    /// Se a animação que toca uma vez já terminou depois de
    /// <paramref name="elapsedMs"/>. Só o ataque termina: dura o maior número
    /// de quadros dele entre as direções vezes
    /// <see cref="CharacterAnimations.AttackFrameMs"/> (assim a duração não
    /// muda com a direção); ataque que a criatura não tem já terminou.
    /// Parado, andar e morte nunca terminam.
    /// </summary>
    /// <param name="animation">Animação.</param>
    /// <param name="elapsedMs">Tempo desde o começo da animação.</param>
    /// <param name="sheet">Folha da criatura.</param>
    public static bool IsFinished(CreatureAnimation animation, double elapsedMs, CreatureSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (animation != CreatureAnimation.Attack)
        {
            return false;
        }

        var frames = sheet.Strips
            .Where(s => s.Key.Animation == CreatureAnimation.Attack)
            .Select(s => s.Value.Frames)
            .DefaultIfEmpty(0)
            .Max();
        return elapsedMs >= frames * CharacterAnimations.AttackFrameMs;
    }
}
