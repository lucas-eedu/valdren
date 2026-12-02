namespace Valdren.Shared.World;

/// <summary>
/// Erro de um mapa de zona fora do formato aceito pelo <see cref="TmjZoneReader"/>.
/// A mensagem sempre cita o arquivo e o que está errado.
/// </summary>
public sealed class ZoneFormatException : Exception
{
    /// <summary>Cria a exceção para o arquivo e o problema informados.</summary>
    /// <param name="sourceName">Nome ou caminho do arquivo lido.</param>
    /// <param name="problem">Descrição do que está errado, em português.</param>
    /// <param name="innerException">Erro original, quando houver.</param>
    public ZoneFormatException(string sourceName, string problem, Exception? innerException = null)
        : base($"Zona '{sourceName}': {problem}", innerException)
    {
        SourceName = sourceName;
    }

    /// <summary>Nome ou caminho do arquivo que foi recusado.</summary>
    public string SourceName { get; }
}
