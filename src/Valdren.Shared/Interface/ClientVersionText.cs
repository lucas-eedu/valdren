namespace Valdren.Shared.Interface;

/// <summary>
/// Texto do rodapé das telas de entrada, com a versão do cliente e a do
/// protocolo. PROVISÓRIO: o formato é um texto curto de interface.
/// </summary>
public static class ClientVersionText
{
    /// <summary>
    /// Devolve <c>"Cliente &lt;versão&gt; · Protocolo &lt;n&gt;"</c>; versão vazia
    /// ou só com espaços vira <c>"?"</c>.
    /// </summary>
    public static string Format(string? clientVersion, int protocolVersion)
    {
        var version = string.IsNullOrWhiteSpace(clientVersion) ? "?" : clientVersion.Trim();
        return $"Cliente {version} · Protocolo {protocolVersion}";
    }
}
