namespace Valdren.Shared.World;

/// <summary>
/// Referência a um tileset externo (<c>.tsj</c>) na lista <c>tilesets</c> de um mapa.
/// </summary>
/// <param name="FirstGid">Primeiro GID do tileset no mapa (maior que zero).</param>
/// <param name="Source">
/// Caminho do <c>.tsj</c> como está no mapa, relativo à pasta do mapa (por
/// exemplo <c>../tilesets/provisorio.tsj</c>). Resolvido por
/// <see cref="ZoneAssets.ResolveRelativePath"/>.
/// </param>
public sealed record ZoneTilesetRef(int FirstGid, string Source);
