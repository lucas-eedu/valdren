// Gera o tileset PROVISÓRIO de cor sólida, com o tile de árvore. Não grava mais
// nenhuma zona.
//
// As seis zonas dos Campos de Tharn vêm do gerador v2 (tools/Valdren.ZoneGen):
// Desde a issue #146 a Vila de Tharn não sai mais daqui: ela vem do gerador v2
// (configuração em data/geracao/zonas/vila-de-tharn.json).
// Desde a issue #147 os Pastos do Moinho também não saem mais daqui: eles vêm do
// gerador v2 (configuração em data/geracao/zonas/pastos-do-moinho.json).
// Desde a issue #148 o Vau do Tharn também não sai mais daqui: ele vem do gerador
// v2 (configuração em data/geracao/zonas/vau-do-tharn.json).
// Desde a issue #149 as Colinas do Vigia também não saem mais daqui: elas vêm do
// gerador v2 (configuração em data/geracao/zonas/colinas-do-vigia.json).
// Desde a issue #150 as Granjas Queimadas também não saem mais daqui: elas vêm do
// gerador v2 (configuração em data/geracao/zonas/granjas-queimadas.json).
// Desde a issue #151 a Orla da Mata também não sai mais daqui: ela vem do gerador
// v2 (configuração em data/geracao/zonas/orla-da-mata.json).
//
// Nenhuma zona usa mais o tileset provisório; ele continua aqui porque os testes
// o usam (TsjTilesetReaderTests, ZoneAssetsTests, TharnDraftZonesTests e
// tests/Valdren.Tests/Zones/v2-camadas.tmj) e docs/arte/licencas.md o registra.
// Nada é baixado: o PNG e o tileset são montados aqui mesmo.
//
// Como rodar (SDK do .NET 10 ou mais novo, app de arquivo único), da pasta que quiser:
//
//     dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>
//
// Arquivos gravados (sobrescritos a cada execução, sempre com os mesmos bytes):
//
//     data/tilesets/provisorio.png
//     data/tilesets/provisorio.tsj

using System.Globalization;
using System.IO.Compression;
using System.Text;

if (args.Length != 1 || string.IsNullOrWhiteSpace(args[0]))
{
    Console.Error.WriteLine("Uso: dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>");
    return 2;
}

var root = Path.GetFullPath(args[0]);
if (!Directory.Exists(root))
{
    Console.Error.WriteLine($"A raiz do repositório não existe: {root}");
    return 2;
}

var tilesetDir = Path.Combine(root, "data", "tilesets");
try
{
    Directory.CreateDirectory(tilesetDir);
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Não foi possível criar as pastas de data/ em {root}: {ex.Message}");
    return 1;
}

File.WriteAllBytes(Path.Combine(tilesetDir, "provisorio.png"), Draft.TilesetPng());
Draft.WriteText(Path.Combine(tilesetDir, "provisorio.tsj"), Json.Write(Draft.Tileset()));

Console.WriteLine($"Tileset provisório gravado em {tilesetDir}.");
return 0;

/// <summary>Conteúdo provisório: tileset de cor sólida.</summary>
static class Draft
{
    public const int Tile = 32;

    // Tiles novos entram no fim, para os ids já usados não mudarem.
    private static readonly string[] Names = { "grama", "terra", "agua", "parede", "madeira", "agua-rasa", "arvore" };

    // Cores provisórias, na ordem dos ids.
    private static readonly byte[][] Colors =
    {
        new byte[] { 0x4A, 0x7A, 0x3A },
        new byte[] { 0x8A, 0x6A, 0x40 },
        new byte[] { 0x3A, 0x6E, 0xA8 },
        new byte[] { 0x6E, 0x6E, 0x6E },
        new byte[] { 0x7A, 0x4E, 0x2A },
        new byte[] { 0x7A, 0xB4, 0xD8 },
        new byte[] { 0x2A, 0x4A, 0x2A },
    };

    public static void WriteText(string path, string text) =>
        File.WriteAllText(path, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    public static Obj Tileset()
    {
        var tiles = new List<object>();
        for (var i = 0; i < Names.Length; i++)
        {
            tiles.Add(new Obj
            {
                ["id"] = i,
                ["properties"] = new List<object> { Property("nome", "string", Names[i]) },
            });
        }

        return new Obj
        {
            ["columns"] = Names.Length,
            ["image"] = "provisorio.png",
            ["imageheight"] = Tile,
            ["imagewidth"] = Tile * Names.Length,
            ["margin"] = 0,
            ["name"] = "provisorio",
            ["properties"] = new List<object> { Property("provisorio", "bool", true) },
            ["spacing"] = 0,
            ["tilecount"] = Names.Length,
            ["tiledversion"] = "1.10.2",
            ["tileheight"] = Tile,
            ["tiles"] = tiles,
            ["tilewidth"] = Tile,
            ["type"] = "tileset",
            ["version"] = "1.10",
        };
    }

    public static Obj Property(string name, string type, object value) => new()
    {
        ["name"] = name,
        ["type"] = type,
        ["value"] = value,
    };

    /// <summary>PNG RGB 8 bits com os tiles de cor sólida lado a lado.</summary>
    public static byte[] TilesetPng()
    {
        var width = Tile * Colors.Length;
        var height = Tile;

        var raw = new byte[height * (1 + width * 3)];
        var offset = 0;
        for (var y = 0; y < height; y++)
        {
            raw[offset++] = 0; // filtro "nenhum"
            for (var x = 0; x < width; x++)
            {
                var color = Colors[x / Tile];
                raw[offset++] = color[0];
                raw[offset++] = color[1];
                raw[offset++] = color[2];
            }
        }

        byte[] compressed;
        using (var buffer = new MemoryStream())
        {
            using (var zlib = new ZLibStream(buffer, CompressionLevel.NoCompression, leaveOpen: true))
            {
                zlib.Write(raw, 0, raw.Length);
            }

            compressed = buffer.ToArray();
        }

        using var png = new MemoryStream();
        png.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });

        var header = new byte[13];
        WriteBigEndian(header, 0, (uint)width);
        WriteBigEndian(header, 4, (uint)height);
        header[8] = 8;  // bits por canal
        header[9] = 2;  // tipo de cor: RGB
        header[10] = 0; // compressão
        header[11] = 0; // filtro
        header[12] = 0; // sem entrelaçamento

        WriteChunk(png, "IHDR", header);
        WriteChunk(png, "IDAT", compressed);
        WriteChunk(png, "IEND", Array.Empty<byte>());
        return png.ToArray();
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        var length = new byte[4];
        WriteBigEndian(length, 0, (uint)data.Length);
        stream.Write(length);

        var typeBytes = Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes);
        stream.Write(data);

        var crc = Crc32.Update(0xFFFFFFFFu, typeBytes);
        crc = Crc32.Update(crc, data) ^ 0xFFFFFFFFu;
        var crcBytes = new byte[4];
        WriteBigEndian(crcBytes, 0, crc);
        stream.Write(crcBytes);
    }

    private static void WriteBigEndian(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }
}

/// <summary>CRC-32 do PNG (polinômio 0xEDB88320), com tabela.</summary>
static class Crc32
{
    private static readonly uint[] Table = BuildTable();

    private static uint[] BuildTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }

    public static uint Update(uint crc, byte[] data)
    {
        foreach (var b in data)
        {
            crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return crc;
    }
}

/// <summary>Objeto JSON com as chaves na ordem de inserção.</summary>
sealed class Obj : List<KeyValuePair<string, object>>
{
    public object this[string key]
    {
        set => Add(new KeyValuePair<string, object>(key, value));
    }
}

/// <summary>Escritor de JSON indentado, determinístico, com quebra de linha LF.</summary>
static class Json
{
    public static string Write(object value)
    {
        var sb = new StringBuilder();
        WriteValue(sb, value, 0);
        sb.Append('\n');
        return sb.ToString();
    }

    private static void WriteValue(StringBuilder sb, object value, int depth)
    {
        switch (value)
        {
            case Obj obj:
                WriteObject(sb, obj, depth);
                break;
            case List<object> list:
                WriteList(sb, list, depth);
                break;
            case string text:
                WriteString(sb, text);
                break;
            case bool flag:
                sb.Append(flag ? "true" : "false");
                break;
            case int number:
                sb.Append(number.ToString(CultureInfo.InvariantCulture));
                break;
            default:
                throw new InvalidOperationException($"Tipo sem escrita em JSON: {value.GetType()}");
        }
    }

    private static void WriteObject(StringBuilder sb, Obj obj, int depth)
    {
        if (obj.Count == 0)
        {
            sb.Append("{}");
            return;
        }

        sb.Append("{\n");
        for (var i = 0; i < obj.Count; i++)
        {
            Indent(sb, depth + 1);
            WriteString(sb, obj[i].Key);
            sb.Append(": ");
            WriteValue(sb, obj[i].Value, depth + 1);
            sb.Append(i < obj.Count - 1 ? ",\n" : "\n");
        }

        Indent(sb, depth);
        sb.Append('}');
    }

    private static void WriteList(StringBuilder sb, List<object> list, int depth)
    {
        if (list.Count == 0)
        {
            sb.Append("[]");
            return;
        }

        sb.Append("[\n");
        for (var i = 0; i < list.Count; i++)
        {
            Indent(sb, depth + 1);
            WriteValue(sb, list[i], depth + 1);
            sb.Append(i < list.Count - 1 ? ",\n" : "\n");
        }

        Indent(sb, depth);
        sb.Append(']');
    }

    private static void WriteString(StringBuilder sb, string text)
    {
        sb.Append('"');
        foreach (var c in text)
        {
            switch (c)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                default:
                    if (c < 0x20)
                    {
                        sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        sb.Append(c);
                    }

                    break;
            }
        }

        sb.Append('"');
    }

    private static void Indent(StringBuilder sb, int depth) => sb.Append(' ', depth * 2);
}
