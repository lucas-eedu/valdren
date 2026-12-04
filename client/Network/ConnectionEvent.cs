using Valdren.Shared.Messages;

namespace Valdren.Client.Network;

/// <summary>
/// Evento que a rede entrega à cena pela fila de <see cref="ServerConnection"/>.
/// A cena consome esses eventos na thread principal.
/// </summary>
public abstract record ConnectionEvent;

/// <summary>Chegou uma mensagem do servidor.</summary>
/// <param name="Message">Mensagem decodificada.</param>
public sealed record MessageReceived(IMessage Message) : ConnectionEvent;

/// <summary>
/// Não foi possível conectar (servidor fora do ar, endereço inválido ou prazo
/// esgotado).
/// </summary>
/// <param name="Detail">Detalhe técnico da falha, para registro.</param>
public sealed record ConnectFailed(string Detail) : ConnectionEvent;

/// <summary>
/// A conexão, que chegou a ser aberta, foi encerrada (pelo servidor, por erro
/// de rede ou por dados inválidos).
/// </summary>
/// <param name="Detail">Detalhe técnico do encerramento, para registro.</param>
public sealed record ConnectionClosed(string Detail) : ConnectionEvent;
