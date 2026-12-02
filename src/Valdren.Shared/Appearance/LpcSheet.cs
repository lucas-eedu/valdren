namespace Valdren.Shared.Appearance;

/// <summary>
/// Uma folha de animação de uma camada: a imagem, o tamanho do quadro
/// quadrado, os quadros por linha e as linhas (4, uma por direção, ou 1).
/// </summary>
/// <param name="Path">Caminho relativo a <c>client/assets/provisorio/lpc/</c>, com <c>/</c>.</param>
/// <param name="FrameSize">Lado do quadro em pixels: 64, ou 128 e 192 nos ataques grandes das armas.</param>
/// <param name="Frames">Quadros por linha.</param>
/// <param name="Rows">Linhas: 4 (cima, esquerda, baixo, direita) ou 1.</param>
public sealed record LpcSheet(string Path, int FrameSize, int Frames, int Rows)
{
    /// <summary>Lado do quadro do boneco, em pixels (decidido pelo formato LPC).</summary>
    public const int BaseFrameSize = 64;

    /// <summary>Largura esperada da imagem, em pixels.</summary>
    public int Width => FrameSize * Frames;

    /// <summary>Altura esperada da imagem, em pixels.</summary>
    public int Height => FrameSize * Rows;

    /// <summary>
    /// Deslocamento do quadro em relação ao quadro de 64, nos dois eixos: 0 no
    /// quadro de 64; o quadro grande fica centrado nele (<c>-(FrameSize - 64) / 2</c>).
    /// </summary>
    public int Offset => -(FrameSize - BaseFrameSize) / 2;
}
