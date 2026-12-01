using Valdren.Server;
using Valdren.Shared;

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
    var loop = new FixedTickLoop(new SystemClock(), static () => { });

    Console.WriteLine(
        $"Servidor Valdren iniciado. Versão do protocolo: {Protocol.Version}. " +
        $"Ciclo: {loop.TicksPerSecond} por segundo.");

    await loop.RunAsync(cancellation.Token);

    Console.WriteLine($"Servidor Valdren parado. Passos executados: {loop.TotalSteps}.");
}
finally
{
    // Remove o handler antes do descarte do CancellationTokenSource, para um
    // Ctrl+C tardio não chamar Cancel() num objeto já liberado.
    Console.CancelKeyPress -= cancelHandler;
}

return 0;
