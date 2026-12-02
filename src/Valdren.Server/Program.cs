using System.Net.Sockets;
using Valdren.Server;
using Valdren.Server.Accounts;
using Valdren.Server.Network;
using Valdren.Server.Persistence;
using Valdren.Server.World;
using Valdren.Shared;

if (!ServerOptions.TryParse(args, out var options, out var optionsError))
{
    Console.Error.WriteLine($"Configuração inválida: {optionsError}");
    Console.Error.WriteLine(ServerOptions.Usage);
    return 2;
}

// Zona inicial PROVISÓRIA: fica fixa aqui até a persistência do personagem
// (marco 2). Os mapas vêm de data/zones/, copiados ao lado do executável;
// todos são carregados, cada um numa zona própria.
const string StartZoneId = "vila-de-tharn";
var zonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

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
    // Banco: aplica as migrações pendentes antes de aceitar conexões. O banco
    // nunca é chamado no GameStep nem no FixedTickLoop (thread do ciclo); cada
    // operação abre um DbContext curto pela fábrica de DatabaseSetup.
    bool migrated;
    try
    {
        migrated = await DatabaseSetup.TryMigrateAsync(
            options!.DatabaseConnectionString, Console.Error, cancellation.Token);
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("Servidor Valdren parado antes de subir.");
        return 0;
    }

    if (!migrated)
    {
        return 4;
    }

    var commands = new CommandQueue();
    await using var server = new TcpServer(options!, commands);

    // Contas: o hash (Argon2id) e o banco rodam fora do ciclo; o autenticador
    // devolve o resultado ao ciclo pela fila de comandos.
    var dbFactory = DatabaseSetup.CreateFactory(options!.DatabaseConnectionString);
    var accountService = new AccountService(
        new EfAccountRepository(dbFactory), new PasswordHasher(), Console.Error);
    var authenticator = new QueuedAccountAuthenticator(accountService, commands, Console.Error);

    var clock = new SystemClock();
    var gate = new HandshakeGate(clock, server, authenticator);
    if (!WorldLoader.TryLoadDirectory(
            zonesDir, StartZoneId, clock, server, new ZoneOptions(), Console.Out, out var world, out var worldError))
    {
        Console.Error.WriteLine(worldError);
        return 3;
    }

    // O passo do ciclo é o único consumidor da fila de comandos: a rede só
    // enfileira, e todo efeito no jogo acontece no GameStep, na thread do
    // ciclo (handshake, entrada e saída das zonas, movimento, troca de zona).
    var gameStep = new GameStep(commands, gate, world);
    var loop = new FixedTickLoop(clock, gameStep.Run);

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
        $"Versão do protocolo: {Protocol.Version}. Ciclo: {loop.TicksPerSecond} por segundo. " +
        $"Zonas: {string.Join(", ", world.Zones.Keys.Order(StringComparer.Ordinal))}. " +
        $"Zona inicial: {world.StartZone.ZoneId}.");

    await loop.RunAsync(cancellation.Token);

    // Mesmo token do Ctrl+C: o aceite já parou; agora fecha as sessões e
    // espera, com tempo limite, antes de o processo sair.
    await server.StopAsync();

    Console.WriteLine(
        $"Servidor Valdren parado. Passos executados: {loop.TotalSteps}. " +
        $"Mensagens de jogo recebidas: {gameStep.MessagesReceived}.");
}
finally
{
    // Remove o handler antes do descarte do CancellationTokenSource, para um
    // Ctrl+C tardio não chamar Cancel() num objeto já liberado.
    Console.CancelKeyPress -= cancelHandler;
}

return 0;
