using Valdren.Server.Network;
using Valdren.Shared.Messages;

namespace Valdren.Server.Accounts;

/// <summary>
/// Recebe do handshake um pedido de conta e o resolve fora da thread do ciclo.
/// O resultado volta ao ciclo como <see cref="IncomingCommandKind.AccountCompleted"/>
/// pela fila de comandos; quem chama nunca espera.
/// </summary>
public interface IAccountAuthenticator
{
    /// <summary>
    /// Começa a tratar o pedido e retorna na hora, sem esperar o hash nem o banco.
    /// </summary>
    /// <param name="sessionId">Sessão que fez o pedido.</param>
    /// <param name="operation">Criar conta ou entrar.</param>
    /// <param name="username">Usuário, como o jogador digitou.</param>
    /// <param name="password">Senha; não é guardada nem registrada.</param>
    void Begin(long sessionId, AccountOperation operation, string username, string password);
}

/// <summary>
/// Autenticador do servidor: roda o <see cref="AccountService"/> num
/// <see cref="Task.Run(Func{Task})"/> e escreve o resultado na
/// <see cref="CommandQueue"/>.
/// </summary>
public sealed class QueuedAccountAuthenticator : IAccountAuthenticator
{
    private readonly AccountService _service;
    private readonly CommandQueue _commands;
    private readonly TextWriter _log;

    /// <summary>Cria o autenticador.</summary>
    public QueuedAccountAuthenticator(AccountService service, CommandQueue commands, TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(log);

        _service = service;
        _commands = commands;
        _log = log;
    }

    /// <inheritdoc />
    public void Begin(long sessionId, AccountOperation operation, string username, string password)
    {
        _ = Task.Run(() => RunAsync(sessionId, operation, username, password));
    }

    /// <summary>
    /// Trata o pedido e enfileira o resultado. Exposto para testes; nunca lança.
    /// </summary>
    public async Task RunAsync(long sessionId, AccountOperation operation, string username, string password)
    {
        AccountOutcome outcome;
        try
        {
            outcome = operation == AccountOperation.CreateAccount
                ? await _service.CreateAsync(username, password)
                : await _service.VerifyAsync(username, password);
        }
        catch (Exception ex)
        {
            // Qualquer falha inesperada vira resposta de erro, para a sessão
            // não ficar parada esperando. Só o tipo: a mensagem não é conferida.
            await _log.WriteLineAsync($"Falha inesperada no pedido de conta da sessão {sessionId}: {ex.GetType().Name}");
            outcome = AccountOutcome.Failed(operation, RejectReason.Unknown);
        }

        _commands.TryWrite(IncomingCommand.AccountCompleted(sessionId, outcome));
    }
}
