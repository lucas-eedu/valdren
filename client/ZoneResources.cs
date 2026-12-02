using System.IO;
using System.Reflection;
using System.Text;

namespace Valdren.Client;

/// <summary>
/// Leitura dos arquivos de <c>data/</c> embutidos no assembly do cliente
/// (ver <c>Valdren.Client.csproj</c>). O nome lógico de cada recurso é o caminho
/// relativo com <c>/</c>, por exemplo <c>data/zones/vila-de-tharn.tmj</c>.
/// </summary>
public static class ZoneResources
{
    private static readonly Assembly Owner = typeof(ZoneResources).Assembly;

    /// <summary>Lê um recurso de texto (UTF-8).</summary>
    /// <param name="logicalName">Nome lógico, começando em <c>data/</c>.</param>
    /// <exception cref="FileNotFoundException">Recurso ausente no assembly.</exception>
    public static string ReadText(string logicalName)
    {
        using var stream = Open(logicalName);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>Lê um recurso binário.</summary>
    /// <param name="logicalName">Nome lógico, começando em <c>data/</c>.</param>
    /// <exception cref="FileNotFoundException">Recurso ausente no assembly.</exception>
    public static byte[] ReadBytes(string logicalName)
    {
        using var stream = Open(logicalName);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private static Stream Open(string logicalName) =>
        Owner.GetManifestResourceStream(logicalName)
        ?? throw new FileNotFoundException($"Recurso '{logicalName}' não está embutido no cliente.", logicalName);
}
