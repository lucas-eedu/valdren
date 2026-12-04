using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;

namespace Valdren.Server.Network;

/// <summary>
/// Fila de comandos da rede para o ciclo fixo: várias sessões escrevem, só o
/// passo do ciclo lê (com <see cref="TryRead"/>, no início de cada passo).
/// </summary>
/// <remarks>
/// A fila não tem limite: o ciclo drena tudo a cada passo (20 por segundo), então
/// ela guarda no máximo o que a rede recebe entre dois passos, e cada quadro já
/// é limitado a 64 KiB. Limite de taxa por cliente fica para quando houver
/// regra de jogo.
/// </remarks>
public sealed class CommandQueue
{
    private readonly Channel<IncomingCommand> _channel = Channel.CreateUnbounded<IncomingCommand>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    /// <summary>Itens esperando para serem lidos.</summary>
    public int Count => _channel.Reader.Count;

    /// <summary>Enfileira um item. Nunca bloqueia.</summary>
    /// <returns><c>false</c> só se a fila tiver sido fechada.</returns>
    public bool TryWrite(IncomingCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return _channel.Writer.TryWrite(command);
    }

    /// <summary>Tira o próximo item, se houver. Uso exclusivo do passo do ciclo.</summary>
    public bool TryRead([MaybeNullWhen(false)] out IncomingCommand command) =>
        _channel.Reader.TryRead(out command);

    /// <summary>
    /// Espera o próximo item. Feito para testes e ferramentas; o ciclo usa
    /// <see cref="TryRead"/>, que nunca espera.
    /// </summary>
    public ValueTask<IncomingCommand> ReadAsync(CancellationToken cancellationToken = default) =>
        _channel.Reader.ReadAsync(cancellationToken);
}
