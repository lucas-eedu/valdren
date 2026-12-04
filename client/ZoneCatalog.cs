using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Mapas de todas as zonas embutidas no cliente (<c>data/zones/*.tmj</c>),
/// lidos uma vez, sob demanda, só para os pontos e as saídas usados pela
/// caminhada automática (ver <c>docs/tecnico/caminhada-automatica.md</c>). A
/// grade com colisão usada no caminho é sempre a da zona montada pelo
/// <see cref="ZoneView"/>. Zona que falha na leitura fica de fora.
/// </summary>
public static class ZoneCatalog
{
    private const string Prefix = "data/zones/";
    private const string Extension = ".tmj";

    private static Dictionary<string, ZoneMap>? _zones;
    private static Dictionary<string, IReadOnlyList<ZoneExit>>? _exits;

    /// <summary>Os mapas, por id da zona.</summary>
    public static IReadOnlyDictionary<string, ZoneMap> Zones
    {
        get
        {
            Load();
            return _zones!;
        }
    }

    /// <summary>As saídas de cada zona, por id da zona.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<ZoneExit>> Exits
    {
        get
        {
            Load();
            return _exits!;
        }
    }

    private static void Load()
    {
        if (_zones is not null)
        {
            return;
        }

        var zones = new Dictionary<string, ZoneMap>(StringComparer.Ordinal);
        var names = typeof(ZoneCatalog).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)
                && n.EndsWith(Extension, StringComparison.Ordinal)
                && n.IndexOf('/', Prefix.Length) < 0)
            .OrderBy(n => n, StringComparer.Ordinal);
        foreach (var name in names)
        {
            var id = name.Substring(Prefix.Length, name.Length - Prefix.Length - Extension.Length);
            try
            {
                zones[id] = TmjZoneReader.Read(ZoneResources.ReadText(name), name);
            }
            catch (Exception ex)
            {
                GD.Print($"Zona '{id}' fora da caminhada automática: {ex.Message}");
            }
        }

        _zones = zones;
        _exits = zones.ToDictionary(
            pair => pair.Key, pair => pair.Value.Exits, StringComparer.Ordinal);
    }
}
