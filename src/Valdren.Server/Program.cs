using Valdren.Server;
using Valdren.Shared;

using var cancellation = new CancellationTokenSource();

// Ctrl+C pede a parada limpa em vez de matar o processo.
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

var loop = new FixedTickLoop(new SystemClock(), static () => { });

Console.WriteLine(
    $"Servidor Valdren iniciado. Versão do protocolo: {Protocol.Version}. " +
    $"Ciclo: {loop.TicksPerSecond} por segundo.");

await loop.RunAsync(cancellation.Token);

Console.WriteLine($"Servidor Valdren parado. Passos executados: {loop.TotalSteps}.");
return 0;
