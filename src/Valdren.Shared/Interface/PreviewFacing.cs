using Valdren.Shared.Appearance;

namespace Valdren.Shared.Interface;

/// <summary>
/// Giro do boneco da tela de criação pelas 4 direções, pelos botões e pelo
/// arrasto horizontal. Funções puras, sem Godot. PROVISÓRIO: a ordem do giro
/// (ver <c>docs/design/2026-12-03-valores-provisorios-criacao-de-personagem.md</c>).
/// </summary>
public static class PreviewFacing
{
    // PROVISÓRIO: ciclo do giro para passos positivos ("›"); os negativos ("‹") fazem o inverso.
    private static readonly SpriteFacing[] Cycle =
        [SpriteFacing.Down, SpriteFacing.Right, SpriteFacing.Up, SpriteFacing.Left];

    /// <summary>
    /// A direção depois de <paramref name="steps"/> passos no ciclo
    /// baixo → direita → cima → esquerda → baixo (negativos no sentido
    /// inverso). Aceita qualquer inteiro.
    /// </summary>
    public static SpriteFacing Rotate(SpriteFacing facing, int steps)
    {
        var index = Array.IndexOf(Cycle, facing);
        if (index < 0)
        {
            index = 0;
        }

        var count = Cycle.Length;
        var next = (int)((((long)index + steps) % count + count) % count);
        return Cycle[next];
    }

    /// <summary>
    /// Quantos passos inteiros um arrasto horizontal acumulado vale: um passo
    /// a cada <paramref name="threshold"/> pixels, com o sinal do sentido
    /// (direita positivo). Abaixo do limite, zero.
    /// </summary>
    /// <param name="accumulatedPixels">Deslocamento horizontal acumulado, em pixels de tela.</param>
    /// <param name="threshold">Pixels por passo; maior que 0.</param>
    public static int DragSteps(float accumulatedPixels, float threshold)
    {
        if (!(threshold > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(threshold), threshold, "O limite precisa ser maior que 0.");
        }

        if (float.IsNaN(accumulatedPixels))
        {
            return 0;
        }

        var steps = Math.Truncate(accumulatedPixels / (double)threshold);
        return (int)Math.Clamp(steps, int.MinValue, int.MaxValue);
    }
}
