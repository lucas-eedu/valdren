using System.Globalization;

namespace Valdren.Server.Network;

/// <summary>
/// Configuração do servidor (rede e banco). Os valores padrão são provisórios.
/// </summary>
/// <remarks>
/// Pode ser sobrescrita sem recompilar, por argumentos de linha de comando,
/// em qualquer ordem, nas formas <c>--nome valor</c> ou <c>--nome=valor</c>:
/// <list type="bullet">
/// <item><c>--port N</c>: porta TCP, de 0 a 65535 (0 pede uma porta livre ao sistema).</item>
/// <item><c>--max-connections N</c>: limite de conexões simultâneas, maior que zero.</item>
/// <item><c>--db CONEXÃO</c>: string de conexão do PostgreSQL. Sem a opção, vale a
/// variável de ambiente <c>VALDREN_DB</c>; sem as duas, <see cref="DefaultDatabaseConnectionString"/>.</item>
/// </list>
/// Exemplo: <c>dotnet run --project src/Valdren.Server -- --port 7701 --max-connections 50</c>.
/// Argumento desconhecido, repetido, sem valor ou com valor inválido é recusado.
/// Na forma <c>--nome=valor</c> o texto é dividido só no primeiro <c>=</c>, porque a
/// string de conexão também contém <c>=</c>. A string de conexão nunca aparece
/// inteira nas mensagens, porque contém a senha.
/// </remarks>
public sealed record ServerOptions
{
    /// <summary>Porta padrão do servidor.</summary>
    public const int DefaultPort = 7700;

    /// <summary>Limite padrão de conexões simultâneas.</summary>
    public const int DefaultMaxConnections = 200;

    /// <summary>
    /// Conexão padrão com o banco do <c>docker-compose.yml</c>. A senha
    /// <c>valdren_dev</c> é senha só de desenvolvimento (banco local, exposto
    /// apenas em 127.0.0.1).
    /// </summary>
    public const string DefaultDatabaseConnectionString =
        "Host=127.0.0.1;Port=5432;Database=valdren;Username=valdren;Password=valdren_dev";

    /// <summary>Variável de ambiente com a string de conexão do banco.</summary>
    public const string DatabaseEnvironmentVariable = "VALDREN_DB";

    /// <summary>Texto de ajuda com o formato dos argumentos.</summary>
    public const string Usage =
        "Uso: Valdren.Server [--port N] [--max-connections N] [--db CONEXÃO]. " +
        "Porta de 0 a 65535 (padrão 7700); limite de conexões maior que zero (padrão 200); " +
        "conexão do PostgreSQL (padrão: variável VALDREN_DB ou o banco local do docker-compose.yml).";

    private const string PortName = "--port";
    private const string MaxConnectionsName = "--max-connections";
    private const string DatabaseName = "--db";

    /// <summary>Porta TCP em que o servidor escuta. 0 pede uma porta livre.</summary>
    public int Port { get; init; } = DefaultPort;

    /// <summary>Máximo de conexões simultâneas; as excedentes são fechadas.</summary>
    public int MaxConnections { get; init; } = DefaultMaxConnections;

    /// <summary>String de conexão do PostgreSQL. Contém a senha: não imprimir.</summary>
    public string DatabaseConnectionString { get; init; } = DefaultDatabaseConnectionString;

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

        if (string.IsNullOrWhiteSpace(DatabaseConnectionString))
        {
            return "conexão do banco vazia.";
        }

        return null;
    }

    /// <summary>
    /// Lê as opções dos argumentos de linha de comando e da variável
    /// <c>VALDREN_DB</c>, partindo dos padrões, e valida o resultado.
    /// </summary>
    /// <param name="args">Argumentos recebidos pelo processo.</param>
    /// <param name="options">Opções lidas, quando válidas.</param>
    /// <param name="error">Mensagem de erro, quando inválidas.</param>
    /// <returns><c>true</c> se os argumentos formam uma configuração válida.</returns>
    public static bool TryParse(IReadOnlyList<string> args, out ServerOptions? options, out string? error) =>
        TryParse(args, Environment.GetEnvironmentVariable, out options, out error);

    /// <summary>
    /// Lê as opções como <see cref="TryParse(IReadOnlyList{string}, out ServerOptions?, out string?)"/>,
    /// com a leitura de variáveis de ambiente injetada (para testes).
    /// Precedência da conexão: <c>--db</c> &gt; <c>VALDREN_DB</c> &gt; padrão;
    /// variável vazia ou só com espaços conta como ausente.
    /// </summary>
    /// <param name="args">Argumentos recebidos pelo processo.</param>
    /// <param name="getEnvironmentVariable">Lê uma variável de ambiente pelo nome.</param>
    /// <param name="options">Opções lidas, quando válidas.</param>
    /// <param name="error">Mensagem de erro, quando inválidas.</param>
    /// <returns><c>true</c> se os argumentos formam uma configuração válida.</returns>
    public static bool TryParse(
        IReadOnlyList<string> args,
        Func<string, string?> getEnvironmentVariable,
        out ServerOptions? options,
        out string? error)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(getEnvironmentVariable);

        options = null;
        var result = new ServerOptions();

        var fromEnvironment = getEnvironmentVariable(DatabaseEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            result = result with { DatabaseConnectionString = fromEnvironment };
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            string name;
            string? value;

            // Divide só no primeiro '=': o valor de --db também contém '='.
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

            if (name is not (PortName or MaxConnectionsName or DatabaseName))
            {
                // Só o nome: o argumento inteiro poderia ser uma conexão com senha.
                error = $"argumento desconhecido \"{name}\".";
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

            if (name == DatabaseName)
            {
                result = result with { DatabaseConnectionString = value };
                continue;
            }

            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                // Não repete o valor recebido: ele pode ser uma string de conexão com senha.
                error = $"valor de {name} não é um número inteiro válido.";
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
