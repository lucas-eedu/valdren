using System.IO.Pipelines;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Valdren.Shared.Messages;

namespace Valdren.Server.Network;

/// <summary>
/// Uma conexão de cliente. Lê quadros com <see cref="PipeReader"/> e
/// <see cref="MessageCodec.TryDecode"/>, entrega as mensagens na fila de
/// comandos e escreve as respostas a partir de uma fila de saída própria,
/// consumida por uma tarefa de escrita própria. Não chama lógica de jogo.
/// </summary>
public sealed class ClientSession
{
    /// <summary>Capacidade padrão da fila de saída, em mensagens.</summary>
    public const int DefaultSendQueueCapacity = 256;

    private readonly Socket _socket;
    private readonly NetworkStream _stream;
    private readonly PipeReader _reader;
    private readonly Channel<IServerMessage> _sendQueue;
    private readonly CommandQueue _commands;
    private readonly Action<ClientSession> _onClosed;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TaskCompletionSource _disconnected =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _started;
    private int _closed;
    private int _closing;
    private string? _pendingCloseReason;

    /// <summary>Cria a sessão sobre um socket já aceito. Só começa a ler em <see cref="Start"/>.</summary>
    /// <param name="id">Id da sessão, único no servidor.</param>
    /// <param name="socket">Socket aceito; a sessão passa a ser dona dele.</param>
    /// <param name="commands">Fila onde as mensagens recebidas são entregues.</param>
    /// <param name="onClosed">Chamado uma vez, depois que a sessão terminou de fechar.</param>
    /// <param name="sendQueueCapacity">Capacidade da fila de saída; cheia, a sessão cai como lenta.</param>
    public ClientSession(
        long id,
        Socket socket,
        CommandQueue commands,
        Action<ClientSession> onClosed,
        int sendQueueCapacity = DefaultSendQueueCapacity)
    {
        ArgumentNullException.ThrowIfNull(socket);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(onClosed);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sendQueueCapacity);

        Id = id;
        _socket = socket;
        _commands = commands;
        _onClosed = onClosed;
        RemoteEndPoint = socket.RemoteEndPoint;
        _stream = new NetworkStream(socket, ownsSocket: true);
        _reader = PipeReader.Create(_stream, new StreamPipeReaderOptions(leaveOpen: true));
        _sendQueue = Channel.CreateBounded<IServerMessage>(new BoundedChannelOptions(sendQueueCapacity)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
        });
    }

    /// <summary>Id da sessão.</summary>
    public long Id { get; }

    /// <summary>Endereço remoto do cliente, lido na aceitação.</summary>
    public EndPoint? RemoteEndPoint { get; }

    /// <summary>Motivo da desconexão; <c>null</c> enquanto a sessão está aberta.</summary>
    public string? DisconnectReason { get; private set; }

    /// <summary>Termina quando a sessão fechou por completo. Nunca falha.</summary>
    public Task Completion => _completion.Task;

    /// <summary>Começa a ler e a escrever. Chamar mais de uma vez não tem efeito.</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        _ = Task.Run(RunAsync);
    }

    /// <summary>
    /// Põe a mensagem na fila de saída. Nunca bloqueia o chamador. Com a fila
    /// cheia, a sessão é desconectada como lenta.
    /// </summary>
    /// <returns>
    /// <c>false</c> se a sessão já estava fechada, está fechando depois de
    /// <see cref="SendAndDisconnect"/> ou caiu agora por fila cheia.
    /// </returns>
    public bool Send(IServerMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (_sendQueue.Writer.TryWrite(message))
        {
            return true;
        }

        // Fila completada por SendAndDisconnect não é fila cheia: o motivo do
        // fechamento pendente continua valendo.
        if (Volatile.Read(ref _closed) == 0 && Volatile.Read(ref _closing) == 0)
        {
            Disconnect("fila de saída cheia (cliente lento)");
        }

        return false;
    }

    /// <summary>
    /// Põe a mensagem na fila de saída e fecha a sessão com o motivo dado
    /// depois que tudo o que está na fila foi escrito. Não cancela a escrita
    /// em andamento. Sessão já fechada ou já fechando: não faz nada. Com a fila
    /// cheia, a sessão cai como lenta, como em <see cref="Send"/>.
    /// </summary>
    public void SendAndDisconnect(IServerMessage message, string reason)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(reason);

        if (Volatile.Read(ref _closed) != 0 || Interlocked.Exchange(ref _closing, 1) != 0)
        {
            return;
        }

        if (!_sendQueue.Writer.TryWrite(message))
        {
            if (Volatile.Read(ref _closed) == 0)
            {
                Disconnect("fila de saída cheia (cliente lento)");
            }

            return;
        }

        // O motivo fica gravado antes de completar a fila: o laço de escrita só
        // sai pelo fim da fila depois disso e então o lê.
        Volatile.Write(ref _pendingCloseReason, reason);
        _sendQueue.Writer.TryComplete();
    }

    /// <summary>
    /// Fecha a sessão com o motivo dado. Idempotente: só a primeira chamada vale
    /// e as seguintes não fazem nada nem lançam.
    /// </summary>
    public void Disconnect(string reason)
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        DisconnectReason = reason;
        try
        {
            _sendQueue.Writer.TryComplete();
            _cancellation.Cancel();

            try
            {
                _socket.Shutdown(SocketShutdown.Both);
            }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
            {
                // O socket pode já estar fechado pelo outro lado; segue fechando.
            }

            _socket.Dispose();
        }
        finally
        {
            _disconnected.TrySetResult();
        }
    }

    private async Task RunAsync()
    {
        try
        {
            await Task.WhenAll(ReadLoopAsync(), WriteLoopAsync()).ConfigureAwait(false);

            // Os dois laços chamam Disconnect ao sair; espera a chamada vencedora
            // terminar antes de liberar o que ela usa.
            Disconnect("sessão encerrada");
            await _disconnected.Task.ConfigureAwait(false);

            await _reader.CompleteAsync().ConfigureAwait(false);
            await _stream.DisposeAsync().ConfigureAwait(false);
            _cancellation.Dispose();

            _onClosed(this);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Console.Error.WriteLine($"Sessão {Id}: erro ao fechar: {ex.Message}");
        }
        finally
        {
            _completion.TrySetResult();
        }
    }

    private async Task ReadLoopAsync()
    {
        var reason = "cliente fechou a conexão";
        try
        {
            while (true)
            {
                var result = await _reader.ReadAsync(_cancellation.Token).ConfigureAwait(false);
                var buffer = result.Buffer;
                try
                {
                    while (MessageCodec.TryDecode(ref buffer, out var message))
                    {
                        _commands.TryWrite(IncomingCommand.Received(Id, message!));
                    }

                    if (result.IsCompleted)
                    {
                        if (buffer.Length > 0)
                        {
                            reason = "cliente fechou a conexão no meio de um quadro";
                        }

                        break;
                    }
                }
                finally
                {
                    // Consumido até o último quadro completo; examinado até o fim,
                    // para a próxima leitura esperar mais bytes em vez de girar
                    // em falso com um quadro parcial.
                    _reader.AdvanceTo(buffer.Start, buffer.End);
                }
            }
        }
        catch (InvalidDataException ex)
        {
            reason = $"quadro inválido: {ex.Message}";
        }
        catch (OperationCanceledException) when (_cancellation.IsCancellationRequested)
        {
            // Desconexão pedida por outro caminho; o motivo já foi registrado.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Nada que venha dos bytes ou do socket de um cliente pode derrubar o processo.
            reason = $"erro de rede na leitura: {ex.Message}";
        }
        finally
        {
            Disconnect(reason);
        }
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            var queue = _sendQueue.Reader;
            while (await queue.WaitToReadAsync(_cancellation.Token).ConfigureAwait(false))
            {
                while (queue.TryRead(out var message))
                {
                    var frame = MessageCodec.Encode(message);
                    await _stream.WriteAsync(frame, _cancellation.Token).ConfigureAwait(false);
                }
            }

            // A fila terminou e foi toda escrita. Se foi SendAndDisconnect que a
            // completou, fecha agora com o motivo pendente.
            var pending = Volatile.Read(ref _pendingCloseReason);
            if (pending is not null)
            {
                Disconnect(pending);
            }
        }
        catch (OperationCanceledException) when (_cancellation.IsCancellationRequested)
        {
            // Desconexão pedida por outro caminho.
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            Disconnect($"erro de rede na escrita: {ex.Message}");
        }
    }
}
