using System.Globalization;
using Valdren.Launcher.Core;
using Valdren.Launcher.Core.Update;

// Ferramenta de publicação do cliente (#162).
// Uso: dotnet run --project tools/Valdren.Publish -- manifesto <pastaDoCliente> <versao> <protocolo>
// Grava valdren-versao.json e depois manifesto.json na pasta do cliente exportado.

const string Usage = "Uso: Valdren.Publish manifesto <pastaDoCliente> <versao> <protocolo>";

if (args.Length != 4 || !string.Equals(args[0], "manifesto", StringComparison.Ordinal))
{
    Console.Error.WriteLine(Usage);
    return 2;
}

var folder = args[1];
var version = args[2].Trim();
if (!Directory.Exists(folder))
{
    Console.Error.WriteLine($"Pasta do cliente não encontrada: {folder}");
    return 2;
}

if (version.Length == 0)
{
    Console.Error.WriteLine("A versão não pode ser vazia.");
    return 2;
}

if (!int.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out var protocol) || protocol <= 0)
{
    Console.Error.WriteLine($"Protocolo inválido: {args[3]} (use um número inteiro maior que 0).");
    return 2;
}

try
{
    var manifest = ManifestBuilder.Publish(folder, version, protocol);
    Console.WriteLine(
        $"{ClientLocator.VersionFileName} e {ClientManifest.FileName} gravados: versão {manifest.Version}, " +
        $"protocolo {manifest.Protocol}, {manifest.Files.Count} arquivo(s).");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
{
    Console.Error.WriteLine($"Não foi possível gerar o manifesto: {ex.Message}");
    return 1;
}
