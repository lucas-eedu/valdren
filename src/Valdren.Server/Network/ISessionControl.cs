using Valdren.Shared.Messages;

namespace Valdren.Server.Network;

/// <summary>
/// O que a lógica do ciclo pede à rede sobre uma sessão: enviar, fechar e
/// enviar e depois fechar. Sessão inexistente não faz nada nem lança.
/// </summary>
public interface ISessionControl
{
    /// <summary>Envia uma mensagem à sessão, sem bloquear.</summary>
    /// <returns><c>false</c> se a sessão não existe, já fechou ou caiu por fila cheia.</returns>
    bool TrySend(long sessionId, IServerMessage message);

    /// <summary>Fecha a sessão na hora, com o motivo dado.</summary>
    void Disconnect(long sessionId, string reason);

    /// <summary>
    /// Envia a mensagem e fecha a sessão depois que ela (e o que estava antes
    /// dela na fila de saída) foi escrita.
    /// </summary>
    void SendAndDisconnect(long sessionId, IServerMessage message, string reason);
}
