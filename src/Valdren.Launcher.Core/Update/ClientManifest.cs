using System.Text;
using System.Text.Json;

namespace Valdren.Launcher.Core.Update;

/// <summary>Um arquivo do cliente listado no manifesto.</summary>
/// <param name="Path">Caminho relativo à pasta do jogo, com <c>/</c> como separador.</param>
/// <param name="Size">Tamanho em bytes.</param>
/// <param name="Sha256">SHA-256 do conteúdo, em hexadecimal minúsculo.</param>
public sealed record ManifestFile(string Path, long Size, string Sha256);

/// <summary>
/// Manifesto do cliente (<c>manifesto.json</c>): versão, protocolo e a lista
/// de arquivos com tamanho e SHA-256. O campo <c>assinatura</c> é opcional e
/// fica reservado para a assinatura do manifesto, prevista para antes do
/// lançamento público; nesta etapa ele é lido e ignorado.
/// </summary>
public sealed class ClientManifest
{
    /// <summary>Versão do formato do manifesto aceita por este launcher.</summary>
    public const int CurrentFormat = 1;

    /// <summary>Nome do manifesto remoto, na base de <c>atualizacaoUrl</c>.</summary>
    public const string FileName = "manifesto.json";

    /// <summary>Manifesto local, gravado na pasta do jogo depois de cada atualização.</summary>
    public const string LocalFileName = "valdren-manifesto-local.json";

    /// <summary>Pasta de preparo dentro da pasta do jogo.</summary>
    public const string StagingFolderName = ".valdren-update";

    private static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

    /// <summary>Cria um manifesto. Use <see cref="TryParse"/> para ler um manifesto de fora.</summary>
    public ClientManifest(string version, int protocol, IReadOnlyList<ManifestFile> files, string? signature = null)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(files);
        Version = version;
        Protocol = protocol;
        Files = files;
        Signature = signature;
    }

    /// <summary>Versão do cliente (texto livre, por exemplo <c>0.2.0</c>).</summary>
    public string Version { get; }

    /// <summary>Versão de protocolo do cliente.</summary>
    public int Protocol { get; }

    /// <summary>Arquivos do cliente.</summary>
    public IReadOnlyList<ManifestFile> Files { get; }

    /// <summary>Assinatura do manifesto; reservada, não verificada nesta etapa.</summary>
    public string? Signature { get; }

    /// <summary>
    /// Lê e valida um manifesto. Qualquer problema (JSON inválido, formato
    /// diferente de 1, caminho absoluto, com <c>..</c>, com <c>\</c>, vazio ou
    /// repetido, tamanho negativo, hash fora do formato) recusa o manifesto inteiro.
    /// </summary>
    public static bool TryParse(string? json, out ClientManifest? manifest, out string error)
    {
        manifest = null;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "manifesto vazio";
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                error = "manifesto não é um objeto";
                return false;
            }

            if (!root.TryGetProperty("formato", out var format)
                || format.ValueKind != JsonValueKind.Number
                || !format.TryGetInt32(out var formatValue)
                || formatValue != CurrentFormat)
            {
                error = "formato do manifesto não suportado";
                return false;
            }

            if (!root.TryGetProperty("versao", out var version)
                || version.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(version.GetString()))
            {
                error = "versão ausente";
                return false;
            }

            if (!root.TryGetProperty("protocolo", out var protocol)
                || protocol.ValueKind != JsonValueKind.Number
                || !protocol.TryGetInt32(out var protocolValue)
                || protocolValue <= 0)
            {
                error = "protocolo inválido";
                return false;
            }

            string? signature = null;
            if (root.TryGetProperty("assinatura", out var signatureElement)
                && signatureElement.ValueKind != JsonValueKind.Null)
            {
                if (signatureElement.ValueKind != JsonValueKind.String)
                {
                    error = "assinatura inválida";
                    return false;
                }

                signature = signatureElement.GetString();
            }

            if (!root.TryGetProperty("arquivos", out var filesElement)
                || filesElement.ValueKind != JsonValueKind.Array)
            {
                error = "lista de arquivos ausente";
                return false;
            }

            var files = new List<ManifestFile>();
            foreach (var item in filesElement.EnumerateArray())
            {
                if (!TryReadFile(item, out var file, out error))
                {
                    return false;
                }

                files.Add(file!);
            }

            if (!HasConsistentPaths(files, out error))
            {
                return false;
            }

            manifest = new ClientManifest(version.GetString()!.Trim(), protocolValue, files, signature);
            return true;
        }
        catch (JsonException)
        {
            error = "JSON inválido";
            return false;
        }
    }

    /// <summary>
    /// Diz se o caminho é relativo, usa só <c>/</c>, não sai da pasta do jogo,
    /// não tem trecho terminado em ponto ou espaço nem nome reservado do
    /// Windows e não aponta para a pasta de preparo nem para o manifesto local.
    /// </summary>
    public static bool IsSafeRelativePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)
            || path.Contains('\\', StringComparison.Ordinal)
            || path.Contains(':', StringComparison.Ordinal)
            || path.StartsWith('/')
            || path.Any(char.IsControl)
            || System.IO.Path.IsPathRooted(path))
        {
            return false;
        }

        var segments = path.Split('/');
        foreach (var segment in segments)
        {
            if (segment.Length == 0
                || segment == "."
                || segment == ".."
                || segment.Trim().Length == 0
                || segment.EndsWith('.')
                || segment.EndsWith(' ')
                || IsReservedWindowsName(segment))
            {
                return false;
            }
        }

        if (PathComparer.Equals(segments[0], StagingFolderName))
        {
            return false;
        }

        return !(segments.Length == 1 && PathComparer.Equals(segments[0], LocalFileName));
    }

    /// <summary>
    /// Nome reservado do Windows (<c>CON</c>, <c>PRN</c>, <c>AUX</c>, <c>NUL</c>,
    /// <c>COM1</c>–<c>COM9</c>, <c>LPT1</c>–<c>LPT9</c>), com ou sem extensão.
    /// </summary>
    private static bool IsReservedWindowsName(string segment)
    {
        var dot = segment.IndexOf('.', StringComparison.Ordinal);
        var name = (dot >= 0 ? segment[..dot] : segment).TrimEnd(' ');
        if (name.Length == 3)
        {
            return name.Equals("CON", StringComparison.OrdinalIgnoreCase)
                || name.Equals("PRN", StringComparison.OrdinalIgnoreCase)
                || name.Equals("AUX", StringComparison.OrdinalIgnoreCase)
                || name.Equals("NUL", StringComparison.OrdinalIgnoreCase);
        }

        return name.Length == 4
            && (name.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || name.StartsWith("LPT", StringComparison.OrdinalIgnoreCase))
            && name[3] is >= '1' and <= '9';
    }

    /// <summary>Diz se o texto é um SHA-256 em hexadecimal minúsculo (64 caracteres).</summary>
    public static bool IsSha256Hex(string? value) =>
        value is { Length: 64 } && value.All(c => c is (>= '0' and <= '9') or (>= 'a' and <= 'f'));

    /// <summary>Grava o manifesto em JSON, com os nomes em português.</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteNumber("formato", CurrentFormat);
            writer.WriteString("versao", Version);
            writer.WriteNumber("protocolo", Protocol);
            if (Signature is not null)
            {
                writer.WriteString("assinatura", Signature);
            }

            writer.WriteStartArray("arquivos");
            foreach (var file in Files)
            {
                writer.WriteStartObject();
                writer.WriteString("caminho", file.Path);
                writer.WriteNumber("tamanho", file.Size);
                writer.WriteString("sha256", file.Sha256);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    private static bool TryReadFile(JsonElement item, out ManifestFile? file, out string error)
    {
        file = null;
        error = string.Empty;
        if (item.ValueKind != JsonValueKind.Object)
        {
            error = "arquivo do manifesto não é um objeto";
            return false;
        }

        if (!item.TryGetProperty("caminho", out var pathElement)
            || pathElement.ValueKind != JsonValueKind.String
            || !IsSafeRelativePath(pathElement.GetString()))
        {
            error = "caminho de arquivo inválido";
            return false;
        }

        if (!item.TryGetProperty("tamanho", out var sizeElement)
            || sizeElement.ValueKind != JsonValueKind.Number
            || !sizeElement.TryGetInt64(out var size)
            || size < 0)
        {
            error = $"tamanho inválido em {pathElement.GetString()}";
            return false;
        }

        if (!item.TryGetProperty("sha256", out var hashElement)
            || hashElement.ValueKind != JsonValueKind.String
            || !IsSha256Hex(hashElement.GetString()))
        {
            error = $"SHA-256 inválido em {pathElement.GetString()}";
            return false;
        }

        file = new ManifestFile(pathElement.GetString()!, size, hashElement.GetString()!);
        return true;
    }

    private static bool HasConsistentPaths(List<ManifestFile> files, out string error)
    {
        error = string.Empty;
        var paths = new HashSet<string>(PathComparer);
        foreach (var file in files)
        {
            if (!paths.Add(file.Path))
            {
                error = $"caminho repetido: {file.Path}";
                return false;
            }
        }

        // Um arquivo não pode ser, ao mesmo tempo, pasta de outro ("a" e "a/b").
        foreach (var file in files)
        {
            var index = file.Path.IndexOf('/', StringComparison.Ordinal);
            while (index > 0)
            {
                if (paths.Contains(file.Path[..index]))
                {
                    error = $"caminho em conflito: {file.Path}";
                    return false;
                }

                index = file.Path.IndexOf('/', index + 1);
            }
        }

        return true;
    }
}
