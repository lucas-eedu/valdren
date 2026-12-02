namespace Valdren.Shared.World;

/// <summary>
/// Saída de uma zona: um retângulo em tiles que leva o jogador a um tile de
/// outra zona.
/// </summary>
/// <param name="X">Coluna do canto superior esquerdo do retângulo, em tiles.</param>
/// <param name="Y">Fileira do canto superior esquerdo do retângulo, em tiles.</param>
/// <param name="Width">Largura do retângulo, em tiles (maior que zero).</param>
/// <param name="Height">Altura do retângulo, em tiles (maior que zero).</param>
/// <param name="DestinationZone">Nome da zona de destino.</param>
/// <param name="DestinationX">Coluna do tile de destino, em tiles.</param>
/// <param name="DestinationY">Fileira do tile de destino, em tiles.</param>
public sealed record ZoneExit(
    int X,
    int Y,
    int Width,
    int Height,
    string DestinationZone,
    int DestinationX,
    int DestinationY);
