using System.Globalization;

namespace Valdren.Server.Network;

/// <summary>
/// Configuração da rede do servidor. Os valores padrão são provisórios.
/// </summary>
/// <remarks>
/// Pode ser sobrescrita sem recompilar, por argumentos de linha de comando,
/// em qualquer ordem, nas formas <c>--nome valor</c> ou <c>--nome=valor</c>:
/// <list type="bullet">
/// <item><c>--port N</c>: porta TCP, de 0 a 65535 (0 pede uma porta livre ao sistema).</item>
/// <item><c>--max-connections N</c>: limite de conexões simultâneas, maior que zero.</item>
/// </list>
/// Exemplo: <c>dotnet run --project src/Valdren.Server -- --port 7701 --max-connections 50</c>.
/// Argumento desconhecido, repetido, sem valor ou com valor inválido é recusado.
/// </remarks>
public sealed record ServerOptions
{
    /// <summary>Porta padrão do servidor.</summary>
    public const int DefaultPort = 7700;

    /// <summary>Limite padrão de conexões simultâneas.</summary>
    public const int DefaultMaxConnections = 200;

    /// <summary>Texto de ajuda com o formato dos argumentos.</summary>
    public const string Usage =
        "Uso: Valdren.Server [--port N] [--max-connections N]. " +
        "Porta de 0 a 65535 (padrão 7700); limite de conexões maior que zero (padrão 200).";

    private const string PortName = "--port";
    private const string MaxConnectionsName = "--max-connections";

    /// <summary>Porta TCP em que o servidor escuta. 0 pede uma porta livre.</summary>
    public int Port { get; init; } = DefaultPort;

    /// <summary>Máximo de conexões simultâneas; as excedentes são fechadas.</summary>
    public int MaxConnections { get; init; } = DefaultMaxConnections;

    /// <summary>
    /// Confere os valores. Devolve <c>null</c> se estiverem válidos, ou a
    /// mensagem de erro.
    /// </summary>
    public string? Validate()
    {
        if (Port is < 0 or > 65535)
        {
            return $"porta {Port} fora do intervalo de 0 a 65535.";
        }

        if (MaxConnections <= 0)
        {
            return $"limite de conexões {MaxConnections} precisa ser maior que zero.";
        }

        return null;
    }

    /// <summary>
    /// Lê as opções dos argumentos de linha de comando, partindo dos padrões,
    /// e valida o resultado.
    /// </summary>
    /// <param name="args">Argumentos recebidos pelo processo.</param>
    /// <param name="options">Opções lidas, quando válidas.</param>
    /// <param name="error">Mensagem de erro, quando inválidas.</param>
    /// <returns><c>true</c> se os argumentos formam uma configuração válida.</returns>
    public static bool TryParse(IReadOnlyList<string> args, out ServerOptions? options, out string? error)
    {
        ArgumentNullException.ThrowIfNull(args);

        options = null;
        var result = new ServerOptions();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            string name;
            string? value;

            var equals = arg.IndexOf('=', StringComparison.Ordinal);
            if (equals >= 0)
            {
                name = arg[..equals];
                value = arg[(equals + 1)..];
            }
            else
            {
                name = arg;
                value = i + 1 < args.Count ? args[++i] : null;
            }

            if (name is not (PortName or MaxConnectionsName))
            {
                error = $"argumento desconhecido \"{arg}\".";
                return false;
            }

            if (!seen.Add(name))
            {
                error = $"argumento {name} informado mais de uma vez.";
                return false;
            }

            if (string.IsNullOrEmpty(value))
            {
                error = $"argumento {name} sem valor.";
                return false;
            }

            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                error = $"valor \"{value}\" de {name} não é um número inteiro válido.";
                return false;
            }

            result = name == PortName
                ? result with { Port = number }
                : result with { MaxConnections = number };
        }

        error = result.Validate();
        if (error is not null)
        {
            return false;
        }

        options = result;
        return true;
    }
}
