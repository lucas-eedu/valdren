using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Client.Network;

/// <summary>
/// Conexão TCP do cliente com o servidor. Conecta, lê e escreve em threads de
/// fundo, sem bloquear a thread principal: a leitura monta as mensagens com
/// <see cref="FrameReader"/> e as entrega em <see cref="Events"/>; o envio
/// passa por uma fila e é feito por uma thread própria. Não chama nenhuma API
/// do Godot: a cena consome <see cref="Events"/> na thread principal.
/// </summary>
public sealed class ServerConnection : IDisposable
{
    /// <summary>Prazo padrão para conectar.</summary>
    public static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(5);

    private readonly string _host;
    private readonly int _port;
    private readonly string _username;
    private readonly AccountOperation _operation;
    private readonly TimeSpan _connectTimeout;
    private readonly object _passwordLock = new();

    // Ao entrar, guardada só até o LoginRequest sair para a fila; então é
    // descartada. Ao criar a conta, segue para o CreateAccountRequest e é
    // descartada no Dispose: criar não entra, o servidor fecha a conexão e o
    // jogador entra depois pelo login, numa conexão nova.
    private string? _password;
    private readonly BlockingCollection<byte[]> _sendQueue = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TcpClient _client = new() { NoDelay = true };
    private int _finished;
    private int _started;
    private int _disposed;

    /// <summary>Prepara a conexão; nada acontece na rede até <see cref="Start"/>.</summary>
    /// <param name="host">Endereço do servidor.</param>
    /// <param name="port">Porta do servidor.</param>
    /// <param name="username">Usuário da conta.</param>
    /// <param name="password">Senha da conta; nunca registrada.</param>
    /// <param name="operation">
    /// Entrar ou criar a conta; criar não entra: o servidor fecha a conexão e o
    /// jogador entra pelo login.
    /// </param>
    /// <param name="connectTimeout">Prazo para conectar; padrão <see cref="DefaultConnectTimeout"/>.</param>
    public ServerConnection(
        string host,
        int port,
        string username,
        string password,
        AccountOperation operation,
        TimeSpan? connectTimeout = null)
    {
        _host = host;
        _port = port;
        _username = username;
        _password = password;
        _operation = operation;
        _connectTimeout = connectTimeout ?? DefaultConnectTimeout;
    }

    /// <summary>Usuário da conta desta conexão (sem a senha).</summary>
    public string Username => _username;

    /// <summary>
    /// Eventos da rede para a cena, na ordem em que aconteceram. Depois de um
    /// <see cref="ConnectFailed"/> ou <see cref="ConnectionClosed"/> não chega
    /// mais nada.
    /// </summary>
    public ConcurrentQueue<ConnectionEvent> Events { get; } = new();

    /// <summary>
    /// Começa a conectar numa thread de fundo. Ao conectar, envia
    /// <see cref="ClientHello"/> com <see cref="Protocol.Version"/> seguido de
    /// <see cref="LoginRequest"/> ou <see cref="CreateAccountRequest"/>. A
    /// seleção de personagem, depois do login aceito, é conduzida pela cena
    /// com <see cref="Send"/>.
    /// </summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        // O ClientHello entra primeiro na fila, para sair antes de qualquer outra mensagem.
        _sendQueue.Add(MessageCodec.Encode(new ClientHello(Protocol.Version)));
        if (_operation == AccountOperation.CreateAccount)
        {
            string password;
            lock (_passwordLock)
            {
                password = _password ?? string.Empty;
            }

            _sendQueue.Add(MessageCodec.Encode(new CreateAccountRequest(_username, password)));
        }
        else
        {
            SendLogin();
        }

        var reader = new Thread(ConnectAndRead)
        {
            IsBackground = true,
            Name = "Valdren rede (leitura)",
        };
        reader.Start();
    }

    /// <summary>
    /// Põe a mensagem na fila de envio; a thread de escrita a envia quando a
    /// conexão estiver aberta. Ignorada depois do encerramento.
    /// </summary>
    public void Send(IClientMessage message)
    {
        var frame = MessageCodec.Encode(message);
        try
        {
            _sendQueue.Add(frame);
        }
        catch (InvalidOperationException)
        {
            // Fila já fechada (ObjectDisposedException deriva desta): a conexão terminou.
        }
    }

    /// <summary>
    /// Envia o <see cref="LoginRequest"/> com o usuário e a senha desta conexão
    /// e descarta a senha. Chamado só no <see cref="Start"/> ao entrar; ao
    /// criar a conta não há login nesta conexão (o servidor a fecha e o jogador
    /// entra pelo login). Sem efeito se a senha já foi usada.
    /// </summary>
    public void SendLogin()
    {
        string? password;
        lock (_passwordLock)
        {
            password = _password;
            _password = null;
        }

        if (password is not null)
        {
            Send(new LoginRequest(_username, password));
        }
    }

    /// <summary>Fecha o socket e encerra as threads de leitura e escrita.</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        lock (_passwordLock)
        {
            _password = null;
        }

        // Marca como encerrada sem gerar evento: quem descarta não espera aviso.
        Interlocked.Exchange(ref _finished, 1);
        _cancellation.Cancel();
        _sendQueue.CompleteAdding();
        _client.Close();
    }

    private void ConnectAndRead()
    {
        NetworkStream stream;
        try
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(_cancellation.Token))
            {
                timeout.CancelAfter(_connectTimeout);
                _client.ConnectAsync(_host, _port, timeout.Token).AsTask().GetAwaiter().GetResult();
            }

            stream = _client.GetStream();
        }
        catch (Exception ex) when (ex is SocketException or OperationCanceledException or IOException
                                       or ObjectDisposedException or ArgumentException or InvalidOperationException)
        {
            Finish(new ConnectFailed(ex.Message));
            return;
        }

        var writer = new Thread(() => WriteLoop(stream))
        {
            IsBackground = true,
            Name = "Valdren rede (escrita)",
        };
        writer.Start();

        ReadLoop(stream);
    }

    private void ReadLoop(NetworkStream stream)
    {
        var frames = new FrameReader();
        var chunk = new byte[4096];
        try
        {
            while (true)
            {
                var read = stream.Read(chunk, 0, chunk.Length);
                if (read == 0)
                {
                    Finish(new ConnectionClosed("O servidor fechou a conexão."));
                    return;
                }

                frames.Append(chunk.AsSpan(0, read));
                while (frames.TryRead(out var message))
                {
                    if (message is not null)
                    {
                        Events.Enqueue(new MessageReceived(message));
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException
                                       or InvalidDataException or InvalidOperationException)
        {
            Finish(new ConnectionClosed(ex.Message));
        }
    }

    private void WriteLoop(NetworkStream stream)
    {
        try
        {
            foreach (var frame in _sendQueue.GetConsumingEnumerable(_cancellation.Token))
            {
                stream.Write(frame, 0, frame.Length);
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException
                                       or OperationCanceledException or InvalidOperationException)
        {
            Finish(new ConnectionClosed(ex.Message));
        }
    }

    /// <summary>
    /// Entrega o evento final uma única vez e fecha o socket, o que também
    /// encerra a outra thread.
    /// </summary>
    private void Finish(ConnectionEvent final)
    {
        if (Interlocked.Exchange(ref _finished, 1) == 1)
        {
            return;
        }

        Events.Enqueue(final);
        try
        {
            _cancellation.Cancel();
            _sendQueue.CompleteAdding();
        }
        catch (InvalidOperationException)
        {
            // Já descartado (ObjectDisposedException deriva desta).
        }

        _client.Close();
    }
}
