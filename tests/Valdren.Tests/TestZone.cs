using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>
/// Zona de teste de 32×32 tiles, escrita como texto no código. Era a zona do
/// marco 0; desde que as zonas do Tiled entraram, fica só nos testes, para
/// conferir colisão e movimento numa grade pequena. O desenho do mapa é
/// técnico e não é conteúdo do jogo.
/// </summary>
/// <remarks>
/// Formato: uma string por fileira, de cima para baixo; <c>#</c> é bloqueado e
/// <c>.</c> é livre. A borda é toda bloqueada e o interior tem três blocos e
/// uma parede curta (fileira 15) com passagem no meio.
/// </remarks>
public static class TestZone
{
    /// <summary>Largura da zona de teste, em tiles.</summary>
    public const int Width = 32;

    /// <summary>Altura da zona de teste, em tiles.</summary>
    public const int Height = 32;

    /// <summary>Coluna do ponto de entrada, em tiles (tile livre).</summary>
    public const int EntryX = 3;

    /// <summary>Fileira do ponto de entrada, em tiles (tile livre).</summary>
    public const int EntryY = 3;

    /// <summary>As 32 fileiras de 32 caracteres da zona de teste.</summary>
    public static IReadOnlyList<string> Rows { get; } = new[]
    {
        "################################", // 0
        "#..............................#", // 1
        "#..............................#", // 2
        "#..............................#", // 3
        "#..............................#", // 4
        "#..............................#", // 5
        "#.....####.....................#", // 6
        "#.....####.....................#", // 7
        "#.....####.....................#", // 8
        "#..............................#", // 9
        "#..............................#", // 10
        "#..............................#", // 11
        "#..............................#", // 12
        "#..............................#", // 13
        "#..............................#", // 14
        "#.......#######..#######.......#", // 15
        "#..............................#", // 16
        "#..............................#", // 17
        "#..............................#", // 18
        "#..............................#", // 19
        "#.....................####.....#", // 20
        "#.....................####.....#", // 21
        "#.....................####.....#", // 22
        "#.....................####.....#", // 23
        "#....###.......................#", // 24
        "#....###.......................#", // 25
        "#....###.......................#", // 26
        "#..............................#", // 27
        "#..............................#", // 28
        "#..............................#", // 29
        "#..............................#", // 30
        "################################", // 31
    };

    /// <summary>A grade pronta da zona de teste, lida de <see cref="Rows"/>.</summary>
    public static ZoneGrid Grid { get; } = ZoneGrid.FromRows(Rows);
}
