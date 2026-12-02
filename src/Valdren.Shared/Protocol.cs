namespace Valdren.Shared;

/// <summary>
/// Dados do protocolo compartilhados entre cliente e servidor.
/// </summary>
public static class Protocol
{
    /// <summary>
    /// Versão do protocolo. O login vai checar essa versão e recusar
    /// clientes com versão diferente da do servidor. Versão 2: o
    /// <c>ServerWelcome</c> passou a levar o id textual da zona. Versão 3:
    /// nova mensagem <c>ZoneChange</c> (tag 105), para a troca de zona pelas
    /// saídas. Versão 4: contas com usuário e senha; o <c>ClientHello</c> leva
    /// só a versão, e entram <c>CreateAccountRequest</c> (tag 2),
    /// <c>LoginRequest</c> (tag 3), <c>AccountResult</c> (tag 106) e os
    /// motivos de recusa 4 a 7.
    /// </summary>
    public const int Version = 4;

    /// <summary>
    /// Tamanho máximo, em bytes, do conteúdo de um quadro (64 KiB),
    /// sem contar os 4 bytes do prefixo de tamanho.
    /// </summary>
    public const int MaxFrameLength = 65536;
}
