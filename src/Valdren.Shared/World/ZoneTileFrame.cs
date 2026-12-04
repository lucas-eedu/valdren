namespace Valdren.Shared.World;

/// <summary>Um quadro da animação de um tile do tileset (lista <c>animation</c> do Tiled).</summary>
/// <param name="LocalId">Id local do tile mostrado neste quadro, a partir de 0.</param>
/// <param name="DurationMs">Duração do quadro, em milissegundos (maior que zero).</param>
public readonly record struct ZoneTileFrame(int LocalId, int DurationMs);
