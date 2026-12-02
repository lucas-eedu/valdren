namespace Valdren.Shared;

/// <summary>
/// Dados do protocolo compartilhados entre cliente e servidor.
/// </summary>
public static class Protocol
{
    /// <summary>
    /// Versão do protocolo. O login vai checar essa versão e recusar
    /// clientes com versão diferente da do servidor. Versão 2: o
    /// <c>ServerWelcome</c> passou a levar o id textual da zona.
    /// </summary>
    public const int Version = 2;

    /// <summary>
    /// Tamanho máximo, em bytes, do conteúdo de um quadro (64 KiB),
    /// sem contar os 4 bytes do prefixo de tamanho.
    /// </summary>
    public const int MaxFrameLength = 65536;
}
