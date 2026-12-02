using System.Net.Sockets;
using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Shared;

if (!ServerOptions.TryParse(args, out var options, out var optionsError))
{
    Console.Error.WriteLine($"Configuração inválida: {optionsError}");
    Console.Error.WriteLine(ServerOptions.Usage);
    return 2;
}

using var cancellation = new CancellationTokenSource();

// Ctrl+C pede a parada limpa em vez de matar o processo.
ConsoleCancelEventHandler cancelHandler = (_, e) =>
{
    e.Cancel = true;
    try
    {
        cancellation.Cancel();
    }
    catch (ObjectDisposedException)
    {
        // O handler pode estar rodando em outra thread no instante em que o
        // CancellationTokenSource é descartado; nesse caso o servidor já está
        // saindo e não há o que cancelar.
    }
};
Console.CancelKeyPress += cancelHandler;

try
{
    var commands = new CommandQueue();
    await using var server = new TcpServer(options!, commands);

    var clock = new SystemClock();
    var gate = new HandshakeGate(clock, server);
    long messagesReceived = 0;

    // O passo do ciclo é o único consumidor da fila de comandos: a rede só
    // enfileira, e todo efeito no jogo acontece aqui, na thread do ciclo.
    // Cada item passa primeiro pelo handshake; o que sobra são mensagens de
    // jogo de sessões dentro do jogo, que nesta etapa o passo só conta.
    var loop = new FixedTickLoop(clock, () =>
    {
        while (commands.TryRead(out var command))
        {
            if (!gate.Handle(command))
            {
                messagesReceived++;
            }
        }

        gate.ExpireTimedOut();
    });

    try
    {
        server.Start(cancellation.Token);
    }
    catch (SocketException ex)
    {
        Console.Error.WriteLine($"Não foi possível escutar na porta {options!.Port}: {ex.Message}");
        return 1;
    }

    Console.WriteLine(
        $"Servidor Valdren iniciado na porta {server.LocalEndPoint?.Port}. " +
        $"Versão do protocolo: {Protocol.Version}. Ciclo: {loop.TicksPerSecond} por segundo.");

    await loop.RunAsync(cancellation.Token);

    // Mesmo token do Ctrl+C: o aceite já parou; agora fecha as sessões e
    // espera, com tempo limite, antes de o processo sair.
    await server.StopAsync();

    Console.WriteLine(
        $"Servidor Valdren parado. Passos executados: {loop.TotalSteps}. " +
        $"Mensagens de jogo recebidas: {messagesReceived}.");
}
finally
{
    // Remove o handler antes do descarte do CancellationTokenSource, para um
    // Ctrl+C tardio não chamar Cancel() num objeto já liberado.
    Console.CancelKeyPress -= cancelHandler;
}

return 0;
