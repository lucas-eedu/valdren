namespace Valdren.Shared;

/// <summary>
/// Dados do protocolo compartilhados entre cliente e servidor.
/// </summary>
public static class Protocol
{
    /// <summary>
    /// Versão do protocolo. O login vai checar essa versão e recusar
    /// clientes com versão diferente da do servidor.
    /// </summary>
    public const int Version = 1;
}
