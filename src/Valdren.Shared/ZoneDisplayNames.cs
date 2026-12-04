namespace Valdren.Shared;

/// <summary>
/// Nome de exibição das zonas, a partir do id usado no protocolo e em
/// <c>data/zones/</c>. Os nomes são **decididos** em
/// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>. PROVISÓRIO: a
/// tabela fica em código; zona sem nome registrado mostra o próprio id, para
/// não quebrar com zonas novas.
/// </summary>
public static class ZoneDisplayNames
{
    private static readonly Dictionary<string, string> ById = new(StringComparer.Ordinal)
    {
        ["vila-de-tharn"] = "Vila de Tharn",
        ["pastos-do-moinho"] = "Pastos do Moinho",
        ["vau-do-tharn"] = "Vau do Tharn",
        ["colinas-do-vigia"] = "Colinas do Vigia",
        ["granjas-queimadas"] = "Granjas Queimadas",
        ["orla-da-mata"] = "Orla da Mata",

        // Pontos de caça dos níveis 20 a 30 (#239): nomes PROVISÓRIOS, a revisar
        // (docs/design/2026-12-04-valores-provisorios-pontos-de-caca.md).
        ["pedreira-velha"] = "Pedreira Velha",
        ["guarnicao-caida"] = "Guarnição Caída",
    };

    /// <summary>Nome de exibição; <c>false</c> para zona sem nome registrado.</summary>
    public static bool TryGet(string? zoneId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? displayName)
    {
        if (zoneId is not null && ById.TryGetValue(zoneId, out var found))
        {
            displayName = found;
            return true;
        }

        displayName = null;
        return false;
    }

    /// <summary>Nome de exibição da zona; o próprio id quando não há nome registrado.</summary>
    public static string For(string zoneId) => TryGet(zoneId, out var name) ? name : zoneId;
}
