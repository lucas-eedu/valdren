namespace Valdren.Shared.World;

/// <summary>
/// Resultado da leitura de uma zona do Tiled: a grade com os tiles bloqueados,
/// as saídas para outras zonas e os pontos marcados no mapa.
/// </summary>
/// <param name="Grid">Grade da zona, com a colisão da camada <c>colisao</c>.</param>
/// <param name="Exits">Saídas da camada <c>saidas</c>, na ordem do arquivo.</param>
/// <param name="Points">Pontos da camada <c>pontos</c>, na ordem do arquivo.</param>
public sealed record ZoneMap(ZoneGrid Grid, IReadOnlyList<ZoneExit> Exits, IReadOnlyList<ZonePoint> Points);
