// Gera os ícones PROVISÓRIOS de cor sólida da barra de skills: um por skill de
// data/skills.json (12 skills, 3 por classe).
//
// Tudo o que este script grava é provisório: cada ícone é um quadrado de cor
// sólida com borda de 2 px na mesma cor a 50 % do brilho, trocado pela arte
// final mais adiante. A cor segue a classe (tons da mesma família por nível 1,
// 5 e 10), para achar a skill rápido na barra. Nada é baixado: o PNG é montado
// aqui mesmo, com os mesmos bytes a cada execução.
//
// Como rodar (SDK do .NET 10 ou mais novo, app de arquivo único), da pasta que quiser:
//
//     dotnet run tools/gerar-icones-de-skills-provisorios.cs -- <raiz do repositório>
//
// Arquivos gravados (sobrescritos a cada execução, sempre com os mesmos bytes),
// em client/assets/provisorio/icones/skills/, um <id da skill>.png para cada
// skill de Icons.Colors.
//
// A chave de cada ícone é a de Valdren.Shared.Skills.SkillIcons.KeyFor; o
// teste SkillIconsTests confere que existe um PNG de 32×32 para cada skill de
// data/skills.json.

using System.IO.Compression;
using System.Text;

if (args.Length != 1 || string.IsNullOrWhiteSpace(args[0]))
{
    Console.Error.WriteLine("Uso: dotnet run tools/gerar-icones-de-skills-provisorios.cs -- <raiz do repositório>");
    return 2;
}

var root = Path.GetFullPath(args[0]);
if (!Directory.Exists(root))
{
    Console.Error.WriteLine($"A raiz do repositório não existe: {root}");
    return 2;
}

var iconsDir = Path.Combine(root, "client", "assets", "provisorio", "icones", "skills");
try
{
    Directory.CreateDirectory(iconsDir);
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Não foi possível criar a pasta dos ícones em {root}: {ex.Message}");
    return 1;
}

foreach (var (skillId, color) in Icons.Colors)
{
    File.WriteAllBytes(Path.Combine(iconsDir, skillId + ".png"), Icons.Png(color));
}

Console.WriteLine($"Ícones de skill gravados em {iconsDir}.");
return 0;

/// <summary>Ícones provisórios de cor sólida.</summary>
static class Icons
{
    /// <summary>Lado do ícone, em pixels (o tile de 32).</summary>
    public const int Size = 32;

    /// <summary>Largura da borda, em pixels.</summary>
    public const int Border = 2;

    /// <summary>
    /// Cores PROVISÓRIAS, por id de skill, na ordem de data/skills.json (por
    /// classe, níveis 1, 5 e 10). Ver
    /// docs/design/2026-12-02-valores-provisorios-mestres-e-barra-de-skills.md.
    /// </summary>
    public static readonly (string SkillId, byte[] Color)[] Colors =
    {
        // DK: vermelhos.
        ("talho-firme", new byte[] { 0xA0, 0x30, 0x30 }),
        ("postura-de-muralha", new byte[] { 0x80, 0x28, 0x28 }),
        ("pancada-de-escudo", new byte[] { 0xC0, 0x50, 0x40 }),

        // Arqueiro: verdes.
        ("flecha-certeira", new byte[] { 0x3C, 0x8A, 0x3C }),
        ("disparo-rasteiro", new byte[] { 0x2E, 0x6E, 0x2E }),
        ("flecha-rompe-guarda", new byte[] { 0x5A, 0xA0, 0x5A }),

        // Mago: azul, laranja (fogo) e azul claro (gelo).
        ("seta-de-brasa", new byte[] { 0x3C, 0x5A, 0xB4 }),
        ("circulo-de-brasas", new byte[] { 0xC0, 0x60, 0x20 }),
        ("geada-rasteira", new byte[] { 0x70, 0xA0, 0xD0 }),

        // Healer: dourados.
        ("toque-de-alivio", new byte[] { 0xD2, 0xB4, 0x3C }),
        ("lampejo-do-cetro", new byte[] { 0xE8, 0xE0, 0xB0 }),
        ("guarda-partilhada", new byte[] { 0xB0, 0x90, 0x30 }),
    };

    /// <summary>PNG RGB 8 bits de 32×32: a cor no meio e a borda a 50 % do brilho.</summary>
    public static byte[] Png(byte[] color)
    {
        var dark = new[] { (byte)(color[0] / 2), (byte)(color[1] / 2), (byte)(color[2] / 2) };

        var raw = new byte[Size * (1 + Size * 3)];
        var offset = 0;
        for (var y = 0; y < Size; y++)
        {
            raw[offset++] = 0; // filtro "nenhum"
            for (var x = 0; x < Size; x++)
            {
                var edge = x < Border || y < Border || x >= Size - Border || y >= Size - Border;
                var pixel = edge ? dark : color;
                raw[offset++] = pixel[0];
                raw[offset++] = pixel[1];
                raw[offset++] = pixel[2];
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
        WriteBigEndian(header, 0, Size);
        WriteBigEndian(header, 4, Size);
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
