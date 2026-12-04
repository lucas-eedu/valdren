using Valdren.Server.Network;
using Valdren.Shared.Messages;

namespace Valdren.Server.Characters;

/// <summary>
/// Recebe do handshake um pedido de personagem e o resolve fora da thread do
/// ciclo. O resultado volta ao ciclo como
/// <see cref="IncomingCommandKind.CharacterCompleted"/> pela fila de comandos;
/// quem chama nunca espera.
/// </summary>
public interface ICharacterRequests
{
    /// <summary>Começa a listar os personagens da conta e retorna na hora.</summary>
    void BeginList(long sessionId, long accountId);

    /// <summary>Começa a criar o personagem na conta, com a aparência pedida, e retorna na hora.</summary>
    void BeginCreate(long sessionId, long accountId, string name, string classId, CharacterLook? look);

    /// <summary>Começa a carregar o personagem da conta para entrar no mundo e retorna na hora.</summary>
    void BeginEnter(long sessionId, long accountId, string name);

    /// <summary>Começa a apagar o personagem da conta e retorna na hora.</summary>
    void BeginDelete(long sessionId, long accountId, string name, string confirmName);
}

/// <summary>
/// Pedidos de personagem do servidor: roda o <see cref="CharacterService"/>
/// num <see cref="Task.Run(Func{Task})"/> e escreve o resultado na
/// <see cref="CommandQueue"/>.
/// </summary>
public sealed class QueuedCharacterRequests : ICharacterRequests
{
    private readonly CharacterService _service;
    private readonly CommandQueue _commands;
    private readonly TextWriter _log;

    /// <summary>Cria o tratador de pedidos.</summary>
    public QueuedCharacterRequests(CharacterService service, CommandQueue commands, TextWriter log)
    {
        ArgumentNullException.ThrowIfNull(service);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(log);

        _service = service;
        _commands = commands;
        _log = log;
    }

    /// <inheritdoc />
    public void BeginList(long sessionId, long accountId) =>
        _ = Task.Run(() => RunAsync(sessionId, CharacterRequestKind.List, () => _service.ListAsync(accountId)));

    /// <inheritdoc />
    public void BeginCreate(long sessionId, long accountId, string name, string classId, CharacterLook? look) =>
        _ = Task.Run(() => RunAsync(
            sessionId, CharacterRequestKind.Create, () => _service.CreateAsync(accountId, name, classId, look)));

    /// <inheritdoc />
    public void BeginEnter(long sessionId, long accountId, string name) =>
        _ = Task.Run(() => RunAsync(sessionId, CharacterRequestKind.Enter, () => _service.EnterAsync(accountId, name)));

    /// <inheritdoc />
    public void BeginDelete(long sessionId, long accountId, string name, string confirmName) =>
        _ = Task.Run(() => RunAsync(
            sessionId, CharacterRequestKind.Delete, () => _service.DeleteAsync(accountId, name, confirmName)));

    /// <summary>
    /// Roda o pedido e enfileira o resultado. Exposto para testes; nunca lança.
    /// </summary>
    public async Task RunAsync(long sessionId, CharacterRequestKind kind, Func<Task<CharacterOutcome>> request)
    {
        ArgumentNullException.ThrowIfNull(request);

        CharacterOutcome outcome;
        try
        {
            outcome = await request();
        }
        catch (Exception ex)
        {
            // Qualquer falha inesperada vira resposta de erro, para a sessão
            // não ficar parada esperando. Só o tipo da exceção.
            await _log.WriteLineAsync($"Falha inesperada no pedido de personagem da sessão {sessionId}: {ex.GetType().Name}");
            outcome = CharacterOutcome.Failed(kind, RejectReason.Unknown);
        }

        _commands.TryWrite(IncomingCommand.CharacterCompleted(sessionId, outcome));
    }
}
