namespace Valdren.Shared.World;

/// <summary>
/// Tira de animação de um tile: os quadros do tile animado postos lado a lado
/// numa fonte de atlas própria do cliente (ver <see cref="ZoneTileAnimations"/>).
/// </summary>
/// <param name="TilesetIndex">Posição do tileset na lista do mapa.</param>
/// <param name="LocalId">Id local do tile animado.</param>
/// <param name="SourceId">Id da fonte de atlas da tira no <c>TileSet</c> do cliente.</param>
/// <param name="Frames">Quadros na ordem do Tiled.</param>
public sealed record ZoneTileStrip(int TilesetIndex, int LocalId, int SourceId, IReadOnlyList<ZoneTileFrame> Frames);
