namespace Valdren.Shared.World;

/// <summary>Tile de uma camada desenhável já separado do GID: tileset e id local.</summary>
/// <param name="TilesetIndex">Posição do tileset na lista <see cref="ZoneMap.Tilesets"/>.</param>
/// <param name="LocalId">Id do tile dentro do tileset, a partir de 0.</param>
public readonly record struct ZoneTileRef(int TilesetIndex, int LocalId);

/// <summary>
/// Funções puras sobre os arquivos de zona em <c>data/</c>: validação do id de
/// zona, caminho do recurso, resolução de caminhos relativos e separação de
/// GID do Tiled. Os caminhos usam sempre <c>/</c> e começam em <c>data/</c>,
/// como os nomes lógicos dos recursos embutidos no cliente.
/// </summary>
public static class ZoneAssets
{
    /// <summary>Pasta raiz dos dados do jogo, sem barra no fim.</summary>
    public const string DataRoot = "data";

    /// <summary>Pasta das zonas, sem barra no fim.</summary>
    public const string ZonesFolder = "data/zones";

    /// <summary>Extensão dos arquivos de zona.</summary>
    public const string ZoneExtension = ".tmj";

    /// <summary>Bits altos do GID com espelhamento e rotação (horizontal, vertical, diagonal e hexagonal).</summary>
    public const uint FlipFlagsMask = 0xF0000000;

    /// <summary>Máscara que tira os bits de espelhamento e rotação do GID.</summary>
    public const uint GidMask = 0x0FFFFFFF;

    /// <summary>
    /// Diz se o id de zona é aceito: não vazio e só com letras minúsculas sem
    /// acento, algarismos e hífen (<c>^[a-z0-9-]+$</c>). É o nome do arquivo da
    /// zona sem extensão.
    /// </summary>
    /// <param name="zoneId">Id a conferir; pode ser nulo.</param>
    public static bool IsValidZoneId(string? zoneId)
    {
        if (string.IsNullOrEmpty(zoneId))
        {
            return false;
        }

        foreach (var c in zoneId)
        {
            if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Caminho do recurso da zona: <c>data/zones/&lt;id&gt;.tmj</c>.</summary>
    /// <param name="zoneId">Id da zona, conferido por <see cref="IsValidZoneId"/>.</param>
    /// <exception cref="ArgumentException">Id fora de <c>^[a-z0-9-]+$</c>.</exception>
    public static string ZoneResourcePath(string zoneId)
    {
        if (!IsValidZoneId(zoneId))
        {
            throw new ArgumentException(
                "O id da zona precisa ter só letras minúsculas sem acento, algarismos e hífen.",
                nameof(zoneId));
        }

        return $"{ZonesFolder}/{zoneId}{ZoneExtension}";
    }

    /// <summary>
    /// Resolve um caminho relativo escrito dentro de um arquivo de dados (o
    /// <c>source</c> de um tileset no mapa, a <c>image</c> de um tileset) a
    /// partir da pasta desse arquivo. Exemplo: <c>../tilesets/provisorio.tsj</c>
    /// a partir de <c>data/zones/vila-de-tharn.tmj</c> dá
    /// <c>data/tilesets/provisorio.tsj</c>.
    /// </summary>
    /// <param name="fromFile">Caminho do arquivo que contém a referência, começando em <c>data/</c>.</param>
    /// <param name="relativePath">Caminho relativo, com <c>/</c> como separador.</param>
    /// <returns>O caminho resolvido, começando em <c>data/</c>.</returns>
    /// <exception cref="ZoneFormatException">
    /// Caminho vazio, absoluto, com <c>\</c> ou <c>:</c>, ou que sai de <c>data/</c>;
    /// a mensagem cita <paramref name="fromFile"/>.
    /// </exception>
    public static string ResolveRelativePath(string fromFile, string relativePath)
    {
        ArgumentNullException.ThrowIfNull(fromFile);
        ArgumentNullException.ThrowIfNull(relativePath);

        if (relativePath.Length == 0
            || relativePath.StartsWith('/')
            || relativePath.Contains('\\')
            || relativePath.Contains(':'))
        {
            throw new ZoneFormatException(
                fromFile,
                $"o caminho '{relativePath}' não é aceito; use um caminho relativo com '/' dentro de '{DataRoot}/'.");
        }

        var parts = new List<string>(fromFile.Split('/'));
        parts.RemoveAt(parts.Count - 1);

        foreach (var segment in relativePath.Split('/'))
        {
            switch (segment)
            {
                case "":
                    throw new ZoneFormatException(fromFile, $"o caminho '{relativePath}' tem uma parte vazia ('//' ou '/' no fim).");
                case ".":
                    break;
                case "..":
                    if (parts.Count == 0)
                    {
                        throw OutsideData(fromFile, relativePath);
                    }

                    parts.RemoveAt(parts.Count - 1);
                    break;
                default:
                    parts.Add(segment);
                    break;
            }
        }

        if (parts.Count < 2 || parts[0] != DataRoot)
        {
            throw OutsideData(fromFile, relativePath);
        }

        return string.Join('/', parts);
    }

    /// <summary>
    /// Separa o GID de uma célula em tileset e id local. Tira antes os bits de
    /// espelhamento e rotação (<see cref="GidMask"/>); o tileset é o de maior
    /// <c>firstgid</c> menor ou igual ao GID.
    /// </summary>
    /// <param name="gid">GID como está no arquivo.</param>
    /// <param name="tilesets">Tilesets do mapa.</param>
    /// <param name="sourceName">Arquivo do mapa, citado na mensagem de erro.</param>
    /// <returns><c>null</c> para célula vazia (GID 0 sem os bits); senão o tileset e o id local.</returns>
    /// <exception cref="ZoneFormatException">Nenhum tileset do mapa cobre o GID.</exception>
    public static ZoneTileRef? SplitGid(uint gid, IReadOnlyList<ZoneTilesetRef> tilesets, string sourceName)
    {
        ArgumentNullException.ThrowIfNull(tilesets);
        ArgumentNullException.ThrowIfNull(sourceName);

        var clean = gid & GidMask;
        if (clean == 0)
        {
            return null;
        }

        var best = -1;
        for (var i = 0; i < tilesets.Count; i++)
        {
            var firstGid = (uint)tilesets[i].FirstGid;
            if (firstGid <= clean && (best < 0 || firstGid > (uint)tilesets[best].FirstGid))
            {
                best = i;
            }
        }

        if (best < 0)
        {
            throw new ZoneFormatException(
                sourceName,
                $"o GID {clean} não pertence a nenhum tileset do mapa; confira a lista 'tilesets' e os 'firstgid'.");
        }

        return new ZoneTileRef(best, (int)(clean - (uint)tilesets[best].FirstGid));
    }

    private static ZoneFormatException OutsideData(string fromFile, string relativePath) =>
        new(fromFile, $"o caminho '{relativePath}' sai da pasta '{DataRoot}/'; os arquivos referenciados precisam ficar dentro dela.");
}
