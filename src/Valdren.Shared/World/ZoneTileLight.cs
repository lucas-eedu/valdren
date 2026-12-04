namespace Valdren.Shared.World;

/// <summary>
/// Luz de um tile do tileset (propriedades <c>luz</c> e <c>luz_raio</c> da
/// lista <c>tiles</c> do <c>.tsj</c>): cada célula com esse tile vira uma
/// fonte de luz no centro dela (<see cref="ZoneLights.Collect"/>).
/// </summary>
/// <param name="Color">Cor da luz (propriedade <c>luz</c>).</param>
/// <param name="RadiusTiles">Raio, em tiles (propriedade <c>luz_raio</c>; ausente é <see cref="ZoneLights.DefaultRadiusTiles"/>).</param>
public sealed record ZoneTileLight(ZoneColor Color, int RadiusTiles);
