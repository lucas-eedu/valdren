namespace Valdren.Shared.World;

/// <summary>
/// Fonte de luz de uma zona: um ponto <c>tipo = luz</c> da camada
/// <c>pontos</c> ou um tile com a propriedade <c>luz</c>. Só o cliente a usa.
/// </summary>
/// <param name="X">Posição horizontal, em pixels de mundo.</param>
/// <param name="Y">Posição vertical, em pixels de mundo.</param>
/// <param name="RadiusTiles">Raio da luz, em tiles (≥ 1).</param>
/// <param name="Color">Cor da luz.</param>
public sealed record ZoneLight(float X, float Y, int RadiusTiles, ZoneColor Color);
