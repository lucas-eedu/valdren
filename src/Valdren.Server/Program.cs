using System.Net.Sockets;
using Valdren.Server;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Network;
using Valdren.Server.Persistence;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.Economy;

if (!ServerOptions.TryParse(args, out var options, out var optionsError))
{
    Console.Error.WriteLine($"Configuração inválida: {optionsError}");
    Console.Error.WriteLine(ServerOptions.Usage);
    return 2;
}

// Zona inicial: onde o personagem novo nasce (no ponto de entrada) e para
// onde vai quem tem a zona ou o tile salvos inválidos. Os mapas vêm de
// data/zones/, copiados ao lado do executável; todos são carregados, cada um
// numa zona própria.
const string StartZoneId = "vila-de-tharn";
var zonesDir = Path.Combine(AppContext.BaseDirectory, "data", "zones");

// Dados do jogo (data/*.json, ao lado do executável): carregados e validados
// antes do banco, para um erro de dados aparecer sem depender dele. Com erro,
// a lista completa vai para o Console.Error.
if (!GameDataSetup.TryLoad(Path.Combine(AppContext.BaseDirectory, "data"), Console.Error, out var gameData))
{
    return 5;
}

// O ouro é um item do inventário: sem ele (ou com outro tipo), as lojas de
// jogador e a fonte de ouro não funcionam, e o servidor não sobe.
if (EconomyRules.GoldItemProblem(gameData) is { } goldProblem)
{
    Console.Error.WriteLine(goldProblem);
    return 5;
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
    if (!WorldLoader.TryLoadDirectory(
            zonesDir,
            StartZoneId,
            clock,
            server,
            gameData,
            new ZoneOptions { GoldPerMonsterLevel = EconomyRules.GoldPerMonsterLevel },
            Console.Out,
            out var world,
            out var worldError))
    {
        Console.Error.WriteLine(worldError);
        return 3;
    }

    // Personagens: o banco roda fora do ciclo. O ciclo só tira cópias
    // imutáveis e as entrega ao gravador; os pedidos de personagem voltam ao
    // ciclo pela fila de comandos. O personagem novo nasce em frente ao NPC
    // da missão 1, já com ela ativa; sem esse tile, no ponto de entrada da
    // zona inicial (FirstAccessPoint, com log).
    var firstAccess = FirstAccessPoint.Resolve(world, gameData, Console.Out);
    var characterRepository = new EfCharacterRepository(dbFactory);
    var saver = new CharacterSaver(characterRepository, Console.Error);

    // Uma só reserva dos personagens no mundo: o handshake reserva e libera,
    // e o serviço a consulta para recusar apagar personagem em jogo.
    var characterReservations = new CharacterReservations();
    var characterService = new CharacterService(
        characterRepository,
        saver,
        gameData,
        firstAccess.ZoneId,
        firstAccess.X,
        firstAccess.Y,
        Console.Error,
        reservations: characterReservations,
        startingQuestId: firstAccess.QuestId);
    var characterRequests = new QueuedCharacterRequests(characterService, commands, Console.Error);

    var gate = new HandshakeGate(
        clock, server, authenticator, characterRequests, reservations: characterReservations);

    // O passo do ciclo é o único consumidor da fila de comandos: a rede só
    // enfileira, e todo efeito no jogo acontece no GameStep, na thread do
    // ciclo (handshake, entrada e saída das zonas, movimento, troca de zona,
    // cópias para o salvamento, regeneração e o estado do jogador).
    var gameStep = new GameStep(commands, gate, world, saver, clock, gameData, server, log: Console.Out);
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

    // Parada limpa: o ciclo já parou, então ler o estado do jogo aqui, na
    // thread principal, é seguro. Salva todos os personagens em jogo antes de
    // fechar as sessões.
    var shutdown = await ShutdownSave.RunAsync(gameStep, saver, ShutdownSave.DefaultTimeout);
    Console.WriteLine(shutdown.Describe());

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
