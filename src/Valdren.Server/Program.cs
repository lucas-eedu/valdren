using System.Net.Sockets;
using Valdren.Server;
using Valdren.Server.Network;
using Valdren.Server.World;
using Valdren.Shared;
using Valdren.Shared.World;

if (!ServerOptions.TryParse(args, out var options, out var optionsError))
{
    Console.Error.WriteLine($"Configuração inválida: {optionsError}");
    Console.Error.WriteLine(ServerOptions.Usage);
    return 2;
}

// Zona inicial PROVISÓRIA: fica fixa aqui até a persistência do personagem
// (marco 2). O mapa vem de data/zones/, copiado ao lado do executável.
const string StartZoneId = "vila-de-tharn";
var startZonePath = Path.Combine(AppContext.BaseDirectory, "data", "zones", StartZoneId + ZoneAssets.ZoneExtension);

ZoneMap startMap;
try
{
    startMap = TmjZoneReader.ReadFile(startZonePath);
}
catch (ZoneFormatException ex)
{
    Console.Error.WriteLine($"O mapa da zona inicial é inválido. {ex.Message}");
    return 3;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Não foi possível ler o mapa da zona inicial '{startZonePath}': {ex.Message}");
    return 3;
}

if (!startMap.Points.Any(p => p.Type == ZonePointType.Entry))
{
    Console.Error.WriteLine(
        $"O mapa da zona inicial '{startZonePath}' não tem ponto de entrada (ponto com 'tipo' igual a 'entrada' na camada 'pontos').");
    return 3;
}

var startEntry = startMap.Points.First(p => p.Type == ZonePointType.Entry);
if (startMap.Grid.IsBlocked(startEntry.X, startEntry.Y))
{
    Console.Error.WriteLine(
        $"O ponto de entrada ({startEntry.X}, {startEntry.Y}) do mapa da zona inicial '{startZonePath}' está num tile bloqueado.");
    return 3;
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
    var zone = Zone.FromMap(StartZoneId, startMap, clock, server, new ZoneOptions());

    // O passo do ciclo é o único consumidor da fila de comandos: a rede só
    // enfileira, e todo efeito no jogo acontece no GameStep, na thread do
    // ciclo (handshake, entrada e saída da zona, movimento).
    var gameStep = new GameStep(commands, gate, zone);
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
        $"Zona: {zone.ZoneId}.");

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
