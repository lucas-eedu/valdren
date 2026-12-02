namespace Valdren.Shared.World;

/// <summary>
/// Resultado da leitura de uma zona do Tiled: a grade com os tiles bloqueados,
/// as saídas para outras zonas, os pontos marcados no mapa e o que o cliente
/// desenha (camadas <c>chao</c> e <c>decoracao</c> e os tilesets usados).
/// </summary>
/// <param name="Grid">Grade da zona, com a colisão da camada <c>colisao</c>.</param>
/// <param name="Exits">Saídas da camada <c>saidas</c>, na ordem do arquivo.</param>
/// <param name="Points">Pontos da camada <c>pontos</c>, na ordem do arquivo.</param>
/// <param name="Ground">GIDs da camada <c>chao</c>.</param>
/// <param name="Decoration">GIDs da camada <c>decoracao</c>.</param>
/// <param name="Tilesets">Tilesets externos da lista <c>tilesets</c>, na ordem do arquivo; vazia quando o mapa não tem.</param>
/// <param name="IsSafe">
/// Propriedade <c>segura</c> do mapa (tipo <c>bool</c> no Tiled): zona segura,
/// sem combate. Ausente é <c>false</c>.
/// </param>
public sealed record ZoneMap(
    ZoneGrid Grid,
    IReadOnlyList<ZoneExit> Exits,
    IReadOnlyList<ZonePoint> Points,
    ZoneTileLayer Ground,
    ZoneTileLayer Decoration,
    IReadOnlyList<ZoneTilesetRef> Tilesets,
    bool IsSafe = false);
