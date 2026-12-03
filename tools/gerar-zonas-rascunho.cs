// Gera os rascunhos PROVISÓRIOS das seis primeiras zonas dos Campos de Tharn
// (Vila de Tharn, Pastos do Moinho, Vau do Tharn, Colinas do Vigia, Granjas
// Queimadas e Orla da Mata) e o tileset provisório de cor sólida, com o tile de
// árvore.
//
// O traçado da Vila e dos Pastos é o da tarefa 8.1e (construções e NPCs da Vila,
// cercado do moinho e distribuição dos monstros dos Pastos); o do Vau é o da tarefa
// 8.1a (rio, ponte quebrada, vau raso, tronco caído e acampamento dos saqueadores);
// o das Colinas é o da tarefa 8.1b (encostas de rocha com duas passagens cada,
// elevação com a ruína da torre de vigia, trilhas, lobos e acólitos do culto); o das
// Granjas é o da tarefa 8.1c (três granjas em ruína, campos queimados com cercas
// caídas, cemitério, mortos e saqueadores); o da Orla é o da tarefa 8.1d (mata que
// fecha de sul para norte, trilhas, santuário escondido com entrada única, acólitos,
// guardiões e o Arauto Cinzento).
// As posições são provisórias; a arte continua provisória, de cor sólida, trocada
// pela arte final mais adiante.
// Resumo da disposição:
//     docs/design/2026-12-02-valores-provisorios-vila-e-pastos.md
//     docs/design/2026-12-02-valores-provisorios-vau-do-tharn.md
//     docs/design/2026-12-02-valores-provisorios-colinas-do-vigia.md
//     docs/design/2026-12-02-valores-provisorios-granjas-queimadas.md
//     docs/design/2026-12-02-valores-provisorios-orla-da-mata.md
// Nada é baixado: o PNG, o tileset e os mapas são montados aqui mesmo.
//
// Como rodar (SDK do .NET 10 ou mais novo, app de arquivo único), da pasta que quiser:
//
//     dotnet run tools/gerar-zonas-rascunho.cs -- <raiz do repositório>
//
// Arquivos gravados (sobrescritos a cada execução, sempre com os mesmos bytes):
//
//     data/tilesets/provisorio.png
//     data/tilesets/provisorio.tsj
//     data/zones/vila-de-tharn.tmj
//     data/zones/pastos-do-moinho.tmj
//     data/zones/vau-do-tharn.tmj
//     data/zones/colinas-do-vigia.tmj
//     data/zones/granjas-queimadas.tmj
//     data/zones/orla-da-mata.tmj
//
// Os .tmj continuam editáveis no Tiled; rodar o script de novo desfaz as edições.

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
var zonesDir = Path.Combine(root, "data", "zones");
try
{
    Directory.CreateDirectory(tilesetDir);
    Directory.CreateDirectory(zonesDir);
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Não foi possível criar as pastas de data/ em {root}: {ex.Message}");
    return 1;
}

File.WriteAllBytes(Path.Combine(tilesetDir, "provisorio.png"), Draft.TilesetPng());
Draft.WriteText(Path.Combine(tilesetDir, "provisorio.tsj"), Json.Write(Draft.Tileset()));
Draft.WriteText(Path.Combine(zonesDir, "vila-de-tharn.tmj"), Json.Write(Draft.VilaDeTharn()));
Draft.WriteText(Path.Combine(zonesDir, "pastos-do-moinho.tmj"), Json.Write(Draft.PastosDoMoinho()));
Draft.WriteText(Path.Combine(zonesDir, "vau-do-tharn.tmj"), Json.Write(Draft.VauDoTharn()));
Draft.WriteText(Path.Combine(zonesDir, "colinas-do-vigia.tmj"), Json.Write(Draft.ColinasDoVigia()));
Draft.WriteText(Path.Combine(zonesDir, "granjas-queimadas.tmj"), Json.Write(Draft.GranjasQueimadas()));
Draft.WriteText(Path.Combine(zonesDir, "orla-da-mata.tmj"), Json.Write(Draft.OrlaDaMata()));

Console.WriteLine($"Rascunhos gravados em {Path.Combine(root, "data")}.");
return 0;

/// <summary>Conteúdo provisório: tileset de cor sólida e os mapas.</summary>
static class Draft
{
    public const int Size = 160;
    public const int Tile = 32;

    // GIDs com firstgid 1; 0 é vazio.
    public const int Grama = 1;
    public const int Terra = 2;
    public const int Agua = 3;
    public const int Parede = 4;
    public const int Madeira = 5;
    public const int AguaRasa = 6;
    public const int Arvore = 7;

    // Tiles novos entram no fim, para os GIDs já usados não mudarem.
    private static readonly string[] Names = { "grama", "terra", "agua", "parede", "madeira", "agua-rasa", "arvore" };

    // Cores provisórias, na ordem dos GIDs.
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

    public static Obj VilaDeTharn()
    {
        var map = new DraftMap();
        map.Fill(map.Ground, 0, 0, Size - 1, Size - 1, Grama);

        // Rio na lateral oeste, em toda a altura.
        map.Fill(map.Ground, 0, 0, 11, Size - 1, Agua);
        map.Fill(map.Collision, 0, 0, 11, Size - 1, Agua);

        // Estrada do portão até o pátio dos mestres, e o terreiro no centro da vila.
        map.Fill(map.Ground, 78, 0, 81, 94, Terra);
        map.Fill(map.Ground, 70, 70, 89, 89, Terra);

        // Paliçada de (40, 40) a (119, 119), com portão nas colunas 78 a 81 da fileira 40.
        map.Outline(40, 40, 119, 119, Madeira);
        map.Clear(78, 40, 81, 40);

        // Construções da vila (traçado PROVISÓRIO da tarefa 8.1e; cada NPC fica no tile
        // logo na frente da sua, e o tile "atrás" dele é da construção).

        // Posto da Capitã, ao norte do terreiro e a leste da estrada, com chão de terra na frente.
        map.Block(84, 56, 93, 64, Madeira);
        map.Fill(map.Ground, 86, 65, 90, 69, Terra);

        // Templo do Irmão Doran (a capela antiga, de pedra), a oeste da estrada, com o adro.
        map.Block(63, 56, 72, 64, Parede);
        map.Fill(map.Ground, 64, 65, 71, 69, Terra);

        // Forja da Olna, a leste do terreiro, com um caminho de terra até ela.
        map.Block(96, 74, 103, 81, Madeira);
        map.Fill(map.Ground, 90, 76, 95, 78, Terra);

        // Casa do Velho Tobias, no canto sudeste, longe da estrada.
        map.Block(98, 96, 104, 102, Madeira);

        // Quadro de avisos na borda norte do terreiro.
        map.Block(83, 70, 85, 70, Madeira);

        // Pátio dos mestres ao sul do terreiro: cerca aberta só na linha da estrada,
        // chão de terra e um poste de treino na frente de cada mestre.
        map.Fill(map.Ground, 67, 95, 92, 107, Terra);
        map.Outline(66, 94, 93, 108, Madeira);
        map.Clear(78, 94, 81, 94);
        map.Block(70, 103, 70, 103, Madeira);
        map.Block(75, 103, 75, 103, Madeira);
        map.Block(84, 103, 84, 103, Madeira);
        map.Block(89, 103, 89, 103, Madeira);

        var exits = new List<object>
        {
            Exit(1, "saida_norte", 78, 0, 4, 1, "pastos-do-moinho", 79, 155, reserved: false),
        };
        var points = new List<object>
        {
            Point(2, "entrada", 80, 80, "entrada"),

            // Renascimento no adro do templo, a 2 tiles do Irmão Doran (PROVISÓRIO).
            Point(3, "renascimento", 69, 67, "renascimento"),

            // Capitã Mareth Ivenn na frente do posto (PROVISÓRIO).
            NpcPoint(4, "mareth", 88, 65, "mareth-ivenn"),

            // Mestres de classe no pátio, cada um na frente do seu poste (PROVISÓRIO).
            NpcPoint(5, "bram", 70, 102, "mestre-bram"),
            NpcPoint(6, "kaela", 75, 102, "mestra-kaela"),
            NpcPoint(7, "velmor", 84, 102, "mestre-velmor"),
            NpcPoint(8, "ilsa", 89, 102, "irma-ilsa"),

            // Quadro de avisos na borda norte do terreiro (PROVISÓRIO).
            NpcPoint(9, "quadro", 84, 71, "quadro-de-avisos-tharn"),

            // Irmão Doran na frente do templo, Olna na frente da forja e o Velho Tobias
            // na frente da casa (PROVISÓRIO).
            NpcPoint(10, "doran", 67, 65, "irmao-doran"),
            NpcPoint(11, "olna", 95, 77, "olna-ferreira"),
            NpcPoint(12, "tobias", 97, 99, "velho-tobias"),
        };

        // Zona segura, sem combate (decidido no documento da região).
        return map.ToJson(exits, points, nextObjectId: 13, safe: true);
    }

    public static Obj PastosDoMoinho()
    {
        var map = new DraftMap();
        map.Fill(map.Ground, 0, 0, Size - 1, Size - 1, Grama);

        // Trilha de ponta a ponta, ligando as duas saídas.
        map.Fill(map.Ground, 78, 0, 81, Size - 1, Terra);

        // Moinho abandonado, fora da trilha.
        map.Block(100, 60, 105, 65, Parede);

        // Cercas caídas: trechos com falhas, sem fechar caminho.
        map.Block(20, 40, 60, 40, Madeira);
        map.Clear(38, 40, 41, 40);
        map.Block(120, 90, 120, 130, Madeira);
        map.Clear(120, 108, 120, 111);
        map.Block(30, 120, 70, 120, Madeira);
        map.Clear(48, 120, 51, 120);

        // Cercado caído em volta do moinho (PROVISÓRIO), com uma abertura em cada lado.
        map.Outline(94, 54, 111, 71, Madeira);
        map.Clear(100, 54, 103, 54);
        map.Clear(100, 71, 103, 71);
        map.Clear(94, 61, 94, 64);
        map.Clear(111, 61, 111, 64);

        // Carroça de suprimento roubada (PROVISÓRIO, tarefa 8.4a), a noroeste, entre os
        // saqueadores do oeste e os da cerca, ao norte da cerca caída da fileira 40.
        map.Block(44, 27, 47, 28, Madeira);

        // A saída norte chega no meio da passagem sul do Vau, 4 tiles para dentro da
        // borda (tabela de passagens da tarefa 8.1); ativa desde a tarefa 8.1a.
        var exits = new List<object>
        {
            Exit(1, "saida_sul", 78, Size - 1, 4, 1, "vila-de-tharn", 79, 4, reserved: false),
            Exit(2, "saida_norte", 78, 0, 4, 1, "vau-do-tharn", 80, 155, reserved: false),
        };

        // Pontos de monstro (distribuição PROVISÓRIA da tarefa 8.1e, níveis 1 a 3):
        // coelhos ao sul, perto da vila; javalis no meio; saqueadores em grupos de 2 ou 3
        // ao norte, perto do caminho para o Vau. Todos ficam fora dos setores vizinhos da
        // chegada da Vila, no tile (79, 155): colunas 48 a 95 com fileiras 128 a 159.
        var points = new List<object>
        {
            MonsterPoint(3, "coelhos_leste", 110, 142, "coelho-de-chifre", quantity: 3, radius: 3, level: 1),
            MonsterPoint(4, "coelhos_oeste", 30, 140, "coelho-de-chifre", quantity: 3, radius: 3, level: 1),
            MonsterPoint(5, "coelhos_cerca", 130, 125, "coelho-de-chifre", quantity: 3, radius: 3, level: 2),
            MonsterPoint(6, "coelhos_noroeste", 20, 110, "coelho-de-chifre", quantity: 2, radius: 3, level: 2),
            MonsterPoint(7, "javalis_oeste", 40, 85, "javali-do-campo", quantity: 2, radius: 3, level: 2),
            MonsterPoint(8, "javalis_trilha", 60, 100, "javali-do-campo", quantity: 2, radius: 3, level: 2),
            MonsterPoint(9, "javalis_moinho", 125, 70, "javali-do-campo", quantity: 2, radius: 3, level: 3),
            MonsterPoint(10, "javalis_leste", 140, 100, "javali-do-campo", quantity: 2, radius: 3, level: 3),
            MonsterPoint(11, "saqueadores_oeste", 30, 25, "saqueador", quantity: 2, radius: 2, level: 2),
            MonsterPoint(12, "saqueadores_cerca", 60, 20, "saqueador", quantity: 3, radius: 2, level: 2),
            MonsterPoint(13, "saqueadores_vau", 110, 25, "saqueador", quantity: 2, radius: 2, level: 3),
            MonsterPoint(14, "saqueadores_moinho", 130, 40, "saqueador", quantity: 3, radius: 2, level: 3),

            // Pontos das missões da região (PROVISÓRIO, tarefa 8.5): erva-de-cicatriz em
            // volta do cercado do moinho, por fora, e o local do moinho dentro do cercado,
            // ao sul do moinho.
            GatherPoint(15, "erva_moinho_1", 90, 50, "erva-de-cicatriz", respawnSeconds: 45),
            GatherPoint(16, "erva_moinho_2", 115, 50, "erva-de-cicatriz", respawnSeconds: 45),
            GatherPoint(17, "erva_moinho_3", 90, 75, "erva-de-cicatriz", respawnSeconds: 45),
            GatherPoint(18, "erva_moinho_4", 115, 75, "erva-de-cicatriz", respawnSeconds: 45),
            LocalPoint(19, "local_moinho", 102, 68, "moinho-abandonado", radius: 3),

            // Pontos das missões principais do ato 1 (PROVISÓRIO, tarefa 8.4a): o local da
            // carroça roubada, ao sul dela, e as pedras trabalhadas nos quatro cantos.
            LocalPoint(20, "local_carroca", 45, 30, "carroca-roubada", radius: 3),
            GatherPoint(21, "pedra_carroca_1", 42, 27, "pedra-trabalhada", respawnSeconds: 30),
            GatherPoint(22, "pedra_carroca_2", 49, 27, "pedra-trabalhada", respawnSeconds: 30),
            GatherPoint(23, "pedra_carroca_3", 42, 30, "pedra-trabalhada", respawnSeconds: 30),
            GatherPoint(24, "pedra_carroca_4", 49, 30, "pedra-trabalhada", respawnSeconds: 30),
        };

        return map.ToJson(exits, points, nextObjectId: 25);
    }

    public static Obj VauDoTharn()
    {
        var map = new DraftMap();
        map.Fill(map.Ground, 0, 0, Size - 1, Size - 1, Grama);

        // Rio largo de oeste a leste, fileiras 70 a 89 (PROVISÓRIO).
        map.Fill(map.Ground, 0, 70, Size - 1, 89, Agua);
        map.Fill(map.Collision, 0, 70, Size - 1, 89, Agua);

        // Vau raso, perto da passagem para as Colinas: água rasa, livre.
        map.Fill(map.Ground, 32, 70, 47, 89, AguaRasa);
        map.Fill(map.Collision, 32, 70, 47, 89, 0);

        // Ponte quebrada na linha da trilha que vem dos Pastos: tabuleiro de madeira
        // nas duas margens; o vão (fileiras 78 a 81) continua água e bloqueia.
        map.Fill(map.Ground, 78, 70, 81, 77, Madeira);
        map.Fill(map.Collision, 78, 70, 81, 77, 0);
        map.Fill(map.Ground, 78, 82, 81, 89, Madeira);
        map.Fill(map.Collision, 78, 82, 81, 89, 0);

        // Segunda travessia: tronco caído, perto da passagem para as Granjas.
        map.Fill(map.Ground, 119, 70, 120, 89, Madeira);
        map.Fill(map.Collision, 119, 70, 120, 89, 0);

        // Trilhas da margem sul: da passagem sul até a ponte, e a que liga o vau,
        // a ponte e o tronco.
        map.Fill(map.Ground, 78, 90, 81, Size - 1, Terra);
        map.Fill(map.Ground, 32, 92, 121, 93, Terra);

        // Trilhas da margem norte: vau → Colinas, tronco → Granjas, a que liga as
        // duas e a do portão sul do acampamento até a ponte.
        map.Fill(map.Ground, 38, 0, 41, 69, Terra);
        map.Fill(map.Ground, 118, 0, 121, 69, Terra);
        map.Fill(map.Ground, 38, 60, 121, 61, Terra);
        map.Fill(map.Ground, 78, 57, 81, 69, Terra);

        // Acampamento dos saqueadores na margem norte: chão de terra, paliçada com
        // portão sul e portão oeste, e duas barracas (PROVISÓRIO).
        map.Fill(map.Ground, 65, 29, 95, 55, Terra);
        map.Outline(64, 28, 96, 56, Madeira);
        map.Clear(78, 56, 81, 56);
        map.Clear(64, 40, 64, 43);
        map.Block(68, 44, 70, 46, Madeira);
        map.Block(90, 44, 92, 46, Madeira);

        // Passagens da tabela da tarefa 8.1: a do sul leva aos Pastos (chegada 4 tiles
        // para dentro, na coluna da saída Vila → Pastos); a das Colinas do Vigia está
        // ativa desde a tarefa 8.1b, e a das Granjas Queimadas, desde a tarefa 8.1c.
        var exits = new List<object>
        {
            Exit(1, "saida_sul", 76, Size - 2, 8, 2, "pastos-do-moinho", 79, 4, reserved: false),
            Exit(2, "saida_colinas", 36, 0, 8, 2, "colinas-do-vigia", 120, 155, reserved: false),
            Exit(3, "saida_granjas", 116, 0, 8, 2, "granjas-queimadas", 40, 155, reserved: false),
        };

        // Pontos de monstro (distribuição PROVISÓRIA da tarefa 8.1a, níveis 3 a 5):
        // javalis perto do vau e da ponte, saqueadores e arqueiros em volta e dentro do
        // acampamento, e o Brask no centro. Todos ficam fora dos setores vizinhos das
        // chegadas (80, 155), (40, 4) e (120, 4).
        var points = new List<object>
        {
            MonsterPoint(4, "javalis_vau_sul", 40, 100, "javali-do-campo", quantity: 2, radius: 3, level: 3),
            MonsterPoint(5, "javalis_ponte_sul", 90, 100, "javali-do-campo", quantity: 2, radius: 3, level: 3),
            MonsterPoint(6, "javalis_vau_norte", 55, 62, "javali-do-campo", quantity: 2, radius: 3, level: 4),
            MonsterPoint(7, "javalis_ponte_norte", 100, 63, "javali-do-campo", quantity: 2, radius: 3, level: 4),
            MonsterPoint(8, "saqueadores_portao", 80, 64, "saqueador", quantity: 3, radius: 2, level: 4),
            MonsterPoint(9, "arqueiro_portao", 70, 64, "saqueador-arqueiro", quantity: 1, radius: 1, level: 4),
            MonsterPoint(10, "saqueadores_oeste", 52, 40, "saqueador", quantity: 2, radius: 2, level: 4),
            MonsterPoint(11, "saqueadores_leste", 110, 40, "saqueador", quantity: 3, radius: 2, level: 5),
            MonsterPoint(12, "saqueadores_norte", 74, 18, "saqueador", quantity: 2, radius: 2, level: 5),
            MonsterPoint(13, "arqueiros_norte", 88, 20, "saqueador-arqueiro", quantity: 2, radius: 2, level: 5),
            MonsterPoint(14, "arqueiros_dentro_oeste", 70, 34, "saqueador-arqueiro", quantity: 2, radius: 2, level: 5),
            MonsterPoint(15, "arqueiros_dentro_leste", 90, 34, "saqueador-arqueiro", quantity: 2, radius: 2, level: 5),
            MonsterPoint(16, "saqueadores_dentro", 80, 50, "saqueador", quantity: 3, radius: 2, level: 5),
            MonsterPoint(17, "brask", 80, 42, "brask-o-meio-nome", quantity: 1, radius: 0, level: 5),

            // Pontos das missões da região (PROVISÓRIO, tarefa 8.5): o local da ponte no
            // tabuleiro sul da ponte quebrada e os juncos no vau raso.
            LocalPoint(18, "local_ponte", 80, 86, "ponte-do-tharn", radius: 2),
            GatherPoint(19, "junco_vau_1", 34, 72, "junco-do-vau", respawnSeconds: 30),
            GatherPoint(20, "junco_vau_2", 45, 76, "junco-do-vau", respawnSeconds: 30),
            GatherPoint(21, "junco_vau_3", 34, 84, "junco-do-vau", respawnSeconds: 30),
            GatherPoint(22, "junco_vau_4", 45, 88, "junco-do-vau", respawnSeconds: 30),

            // Ponto das missões principais do ato 2 (PROVISÓRIO, tarefa 8.4b): o local do
            // acampamento, no canto sudoeste da paliçada, na trilha da margem norte.
            LocalPoint(23, "local_acampamento", 64, 60, "acampamento-do-vau", radius: 3),
        };

        // Não é zona segura (decidido no documento da região).
        return map.ToJson(exits, points, nextObjectId: 24);
    }

    public static Obj ColinasDoVigia()
    {
        var map = new DraftMap();
        map.Fill(map.Ground, 0, 0, Size - 1, Size - 1, Grama);

        // Trilhas de terra (PROVISÓRIO): T1 de sul a norte; T2 da torre, pela rampa
        // leste, até a passagem leste; T3 da porta da torre, pela rampa sul e pela
        // passagem oeste da encosta sul, de volta à T1; T4 da T2, pela passagem oeste
        // da encosta norte, até a T1.
        map.Fill(map.Ground, 118, 0, 121, Size - 1, Terra);
        map.Fill(map.Ground, 47, 78, Size - 1, 81, Terra);
        map.Fill(map.Ground, 38, 81, 41, 131, Terra);
        map.Fill(map.Ground, 38, 130, 121, 131, Terra);
        map.Fill(map.Ground, 68, 22, 71, 77, Terra);
        map.Fill(map.Ground, 68, 22, 121, 23, Terra);

        // Encosta sul: rocha de oeste a leste, com duas passagens.
        map.Block(0, 108, Size - 1, 111, Parede);
        map.Clear(36, 108, 43, 111);
        map.Clear(116, 108, 123, 111);

        // Encosta norte: rocha de oeste a leste, com duas passagens.
        map.Block(0, 40, Size - 1, 43, Parede);
        map.Clear(66, 40, 73, 43);
        map.Clear(116, 40, 123, 43);

        // Elevação da torre: anel de rocha de 2 tiles, com a rampa leste e a rampa sul.
        map.Outline(22, 56, 62, 96, Parede);
        map.Outline(23, 57, 61, 95, Parede);
        map.Clear(61, 78, 62, 81);
        map.Clear(38, 95, 41, 96);

        // Ruína da torre de vigia em cima da elevação: chão de terra, paredes de pedra,
        // porta ao sul e uma brecha (parede caída) a leste. O interior fica livre.
        map.Fill(map.Ground, 35, 69, 45, 79, Terra);
        map.Outline(34, 68, 46, 80, Parede);
        map.Clear(39, 80, 41, 80);
        map.Clear(46, 72, 46, 73);

        // Rochas soltas das colinas pedregosas, fora das trilhas e dos raios de vagar.
        map.Block(12, 30, 17, 34, Parede);
        map.Block(100, 15, 105, 19, Parede);
        map.Block(80, 62, 84, 66, Parede);
        map.Block(140, 50, 145, 54, Parede);
        map.Block(95, 140, 100, 144, Parede);

        // Passagens da tabela da tarefa 8.1, as três ativas: a do sul volta ao Vau; a do
        // leste (Granjas Queimadas) está ativa desde a tarefa 8.1c, e a do norte (Orla da
        // Mata), desde a tarefa 8.1d.
        var exits = new List<object>
        {
            Exit(1, "saida_sul", 116, Size - 2, 8, 2, "vau-do-tharn", 40, 4, reserved: false),
            Exit(2, "saida_granjas", Size - 2, 76, 2, 8, "granjas-queimadas", 4, 80, reserved: false),
            Exit(3, "saida_orla", 116, 0, 8, 2, "orla-da-mata", 40, 155, reserved: false),
        };

        // Pontos de monstro (distribuição PROVISÓRIA da tarefa 8.1b, níveis 5 a 7):
        // lobos em bando pelas encostas, com o nível subindo do sul para o norte, e
        // acólitos do culto só na elevação, perto da torre. Todos ficam fora do interior
        // da torre e dos setores vizinhos das chegadas (120, 155), (155, 80) e (120, 4).
        var points = new List<object>
        {
            MonsterPoint(4, "lobos_sul_oeste", 30, 125, "lobo-das-colinas", quantity: 3, radius: 3, level: 5),
            MonsterPoint(5, "lobos_sul_centro", 75, 142, "lobo-das-colinas", quantity: 3, radius: 3, level: 5),
            MonsterPoint(6, "lobos_sudeste", 150, 122, "lobo-das-colinas", quantity: 3, radius: 3, level: 6),
            MonsterPoint(7, "lobos_meio_norte", 92, 54, "lobo-das-colinas", quantity: 4, radius: 3, level: 6),
            MonsterPoint(8, "lobos_meio_leste", 100, 95, "lobo-das-colinas", quantity: 4, radius: 3, level: 6),
            MonsterPoint(9, "lobos_norte_oeste", 40, 20, "lobo-das-colinas", quantity: 4, radius: 3, level: 7),
            MonsterPoint(10, "lobos_norte_centro", 85, 30, "lobo-das-colinas", quantity: 3, radius: 3, level: 7),
            MonsterPoint(11, "lobos_nordeste", 150, 30, "lobo-das-colinas", quantity: 3, radius: 3, level: 7),
            MonsterPoint(12, "acolitos_torre_leste", 52, 74, "acolito-do-culto", quantity: 2, radius: 2, level: 7),
            MonsterPoint(13, "acolitos_torre_sul", 40, 88, "acolito-do-culto", quantity: 2, radius: 2, level: 7),
            MonsterPoint(14, "acolito_torre_norte", 40, 62, "acolito-do-culto", quantity: 1, radius: 1, level: 7),

            // Ponto das missões da região (PROVISÓRIO, tarefa 8.5): a insígnia do vigia na
            // trilha, ao pé da rampa sul da elevação, fora da torre.
            GatherPoint(15, "insignia_rampa_sul", 40, 100, "insignia-do-vigia", respawnSeconds: 30),

            // Pontos das missões principais do ato 3 (PROVISÓRIO, tarefa 8.4c): o local da
            // torre no centro do interior e o sinal do culto no canto noroeste dele.
            LocalPoint(16, "local_torre", 40, 74, "torre-de-vigia", radius: 3),
            GatherPoint(17, "sinal_torre", 37, 71, "sinal-do-culto", respawnSeconds: 30),
        };

        // Não é zona segura (decidido no documento da região).
        return map.ToJson(exits, points, nextObjectId: 18);
    }

    public static Obj GranjasQueimadas()
    {
        var map = new DraftMap();
        map.Fill(map.Ground, 0, 0, Size - 1, Size - 1, Grama);

        // Estradas de terra (PROVISÓRIO), em anel com uma travessa: E1 a oeste, da
        // passagem sul à passagem norte; E2 da passagem oeste até a E4; E3 ao norte;
        // E4 a leste; E5 ao sul.
        map.Fill(map.Ground, 38, 0, 41, Size - 1, Terra);
        map.Fill(map.Ground, 0, 78, 121, 81, Terra);
        map.Fill(map.Ground, 41, 28, 121, 31, Terra);
        map.Fill(map.Ground, 118, 28, 121, 131, Terra);
        map.Fill(map.Ground, 41, 128, 121, 131, Terra);

        // Campos de terra queimada: norte, sul e leste.
        map.Fill(map.Ground, 88, 36, 114, 74, Terra);
        map.Fill(map.Ground, 64, 86, 80, 124, Terra);
        map.Fill(map.Ground, 126, 66, 156, 90, Terra);

        // Granja do Norte: casa 1 com porta ao sul, celeiro 1 desabado e a cerca caída
        // do campo norte, aberta nos quatro lados.
        map.Fill(map.Ground, 53, 39, 63, 47, Terra);
        map.Outline(52, 38, 64, 48, Madeira);
        map.Clear(57, 48, 59, 48);
        map.Block(72, 36, 82, 44, Madeira);
        map.Outline(86, 34, 116, 76, Madeira);
        map.Clear(100, 34, 103, 34);
        map.Clear(86, 44, 86, 47);
        map.Clear(116, 54, 116, 57);
        map.Clear(98, 76, 101, 76);

        // Granja do Sul: casa 3 com porta ao norte, celeiro 3 desabado e a cerca caída
        // do campo sul, aberta nos quatro lados.
        map.Fill(map.Ground, 85, 101, 95, 109, Terra);
        map.Outline(84, 100, 96, 110, Madeira);
        map.Clear(89, 100, 91, 100);
        map.Block(100, 112, 108, 120, Madeira);
        map.Outline(62, 84, 82, 126, Madeira);
        map.Clear(70, 84, 73, 84);
        map.Clear(62, 100, 62, 103);
        map.Clear(82, 112, 82, 115);
        map.Clear(70, 126, 73, 126);

        // Granja do Leste: casa 2 com porta a oeste; celeiro 2 com interior, porta ao
        // norte e parede queimada caída a leste; trechos de cerca caída em volta do
        // campo leste, sem fechar área.
        map.Fill(map.Ground, 133, 51, 143, 59, Terra);
        map.Outline(132, 50, 144, 60, Madeira);
        map.Clear(132, 54, 132, 56);
        map.Fill(map.Ground, 131, 97, 147, 109, Terra);
        map.Outline(130, 96, 148, 110, Madeira);
        map.Clear(138, 96, 140, 96);
        map.Clear(148, 102, 148, 104);
        map.Block(124, 64, 158, 64, Madeira);
        map.Clear(130, 64, 133, 64);
        map.Clear(148, 64, 151, 64);
        map.Block(124, 92, 158, 92, Madeira);
        map.Clear(138, 92, 141, 92);
        map.Clear(152, 92, 155, 92);

        // Cemitério no canto nordeste: muro de pedra com portão ao sul e uma brecha a
        // oeste, e 12 lápides; o interior fica de grama.
        map.Outline(128, 8, 152, 26, Parede);
        map.Clear(138, 26, 141, 26);
        map.Clear(128, 15, 128, 18);
        foreach (var column in new[] { 131, 134, 137, 143, 146, 149 })
        {
            map.Block(column, 10, column, 10, Parede);
            map.Block(column, 24, column, 24, Parede);
        }

        // Passagens da tabela da tarefa 8.1: a do sul volta ao Vau e a do oeste, às
        // Colinas do Vigia; a do norte (Orla da Mata) está ativa desde a tarefa 8.1d.
        var exits = new List<object>
        {
            Exit(1, "saida_sul", 36, Size - 2, 8, 2, "vau-do-tharn", 120, 4, reserved: false),
            Exit(2, "saida_colinas", 0, 76, 2, 8, "colinas-do-vigia", 155, 80, reserved: false),
            Exit(3, "saida_orla", 36, 0, 8, 2, "orla-da-mata", 120, 155, reserved: false),
        };

        // Pontos de monstro (distribuição PROVISÓRIA da tarefa 8.1c, níveis 6 a 8):
        // Mortos das Granjas nos campos queimados e no cemitério, saqueadores em grupos
        // de 2 ou 3 em volta das granjas e arqueiros saqueando as casas e o celeiro 2.
        // Todos ficam fora dos setores vizinhos das chegadas (40, 155), (4, 80) e (40, 4).
        var points = new List<object>
        {
            MonsterPoint(4, "mortos_campo_sul", 70, 104, "morto-das-granjas", quantity: 3, radius: 3, level: 6),
            MonsterPoint(5, "mortos_campo_sul_fundo", 72, 118, "morto-das-granjas", quantity: 3, radius: 3, level: 6),
            MonsterPoint(6, "mortos_campo_norte", 96, 46, "morto-das-granjas", quantity: 3, radius: 3, level: 7),
            MonsterPoint(7, "mortos_campo_norte_sul", 106, 66, "morto-das-granjas", quantity: 3, radius: 3, level: 7),
            MonsterPoint(8, "mortos_campo_leste", 140, 78, "morto-das-granjas", quantity: 3, radius: 3, level: 7),
            MonsterPoint(9, "mortos_cemiterio_oeste", 135, 17, "morto-das-granjas", quantity: 2, radius: 1, level: 8),
            MonsterPoint(10, "mortos_cemiterio_leste", 145, 17, "morto-das-granjas", quantity: 2, radius: 1, level: 8),
            MonsterPoint(11, "saqueadores_estrada_sul", 100, 140, "saqueador", quantity: 2, radius: 2, level: 6),
            MonsterPoint(12, "saqueadores_casa_sul", 90, 116, "saqueador", quantity: 3, radius: 2, level: 6),
            MonsterPoint(13, "saqueadores_granja_norte", 58, 60, "saqueador", quantity: 3, radius: 2, level: 7),
            MonsterPoint(14, "saqueadores_casa_leste", 126, 55, "saqueador", quantity: 2, radius: 2, level: 7),
            MonsterPoint(15, "saqueadores_celeiro_leste", 139, 116, "saqueador", quantity: 3, radius: 2, level: 7),
            MonsterPoint(16, "arqueiro_casa_norte", 58, 43, "saqueador-arqueiro", quantity: 1, radius: 0, level: 7),
            MonsterPoint(17, "arqueiro_casa_leste", 138, 55, "saqueador-arqueiro", quantity: 1, radius: 0, level: 7),
            MonsterPoint(18, "arqueiro_casa_sul", 90, 105, "saqueador-arqueiro", quantity: 1, radius: 0, level: 6),
            MonsterPoint(19, "arqueiros_celeiro_leste", 139, 103, "saqueador-arqueiro", quantity: 2, radius: 1, level: 7),

            // Pontos das missões da região (PROVISÓRIO, tarefa 8.5): o local e a caixa de
            // cartas no interior da casa 1 (Granja do Norte) e as espigas no campo sul.
            LocalPoint(20, "local_granja_norte", 58, 45, "casa-da-granja-norte", radius: 3),
            GatherPoint(21, "caixa_granja_norte", 54, 40, "caixa-de-cartas", respawnSeconds: 30),
            GatherPoint(22, "espiga_campo_sul_1", 66, 90, "espiga-das-granjas", respawnSeconds: 30),
            GatherPoint(23, "espiga_campo_sul_2", 78, 92, "espiga-das-granjas", respawnSeconds: 30),
            GatherPoint(24, "espiga_campo_sul_3", 66, 120, "espiga-das-granjas", respawnSeconds: 30),
            GatherPoint(25, "espiga_campo_sul_4", 78, 122, "espiga-das-granjas", respawnSeconds: 30),

            // Ponto das missões principais do ato 3 (PROVISÓRIO, tarefa 8.4c): o local do
            // cemitério no interior, entre os dois grupos de mortos e ao norte do portão.
            LocalPoint(26, "local_cemiterio", 140, 20, "cemiterio-das-granjas", radius: 3),
        };

        // Não é zona segura (decidido no documento da região).
        return map.ToJson(exits, points, nextObjectId: 27);
    }

    public static Obj OrlaDaMata()
    {
        var map = new DraftMap();
        map.Fill(map.Ground, 0, 0, Size - 1, Size - 1, Grama);

        // Mata fechada do meio para o norte (PROVISÓRIO).
        map.Block(0, 0, Size - 1, 117, Arvore);

        // Árvores esparsas ao sul, em tufos de 2×2: a cada 6 tiles nas fileiras 122 a
        // 139 e a cada 10 tiles nas fileiras 140 a 159, abrindo perto das saídas do sul.
        for (var y = 122; y < Size; y++)
        {
            var step = y < 140 ? 6 : 10;
            for (var x = 0; x < Size; x++)
            {
                if (x % step < 2 && y % step < 2)
                {
                    map.Block(x, y, x, y, Arvore);
                }
            }
        }

        // Trilhas: T1 a oeste e T2 a leste, de sul a norte; T3 e T4, as travessas sul e
        // norte; T5, da T4 até a passagem norte.
        map.Clear(38, 58, 41, Size - 1);
        map.Clear(118, 58, 121, Size - 1);
        map.Clear(38, 118, 121, 121);
        map.Clear(38, 58, 121, 61);
        map.Clear(78, 0, 81, 61);

        // Praças das saídas, sem árvores.
        map.Clear(32, 148, 47, Size - 1);
        map.Clear(112, 148, 127, Size - 1);
        map.Clear(72, 0, 87, 9);

        // Clareiras dos acólitos (13×13, centradas nos pontos, junto às trilhas).
        map.Clear(34, 94, 46, 106);
        map.Clear(114, 94, 126, 106);
        map.Clear(54, 54, 66, 66);
        map.Clear(94, 54, 106, 66);
        map.Clear(74, 36, 86, 48);
        map.Clear(74, 118, 86, 130);

        // Clareira do santuário, escondida na mata, e o corredor estreito que a liga à
        // T1: o único acesso a ela.
        map.Clear(54, 70, 106, 110);
        map.Clear(42, 88, 53, 90);

        // Chão de terra só nas trilhas; clareiras, praças e corredor ficam de grama.
        map.Fill(map.Ground, 38, 58, 41, Size - 1, Terra);
        map.Fill(map.Ground, 118, 58, 121, Size - 1, Terra);
        map.Fill(map.Ground, 38, 118, 121, 121, Terra);
        map.Fill(map.Ground, 38, 58, 121, 61, Terra);
        map.Fill(map.Ground, 78, 0, 81, 61, Terra);

        // Santuário do culto: chão de terra, muro de pedra e entrada única ao norte, de
        // costas para o corredor. O interior (35×23) fica livre para a luta de grupo.
        map.Fill(map.Ground, 63, 79, 97, 101, Terra);
        map.Outline(62, 78, 98, 102, Parede);
        map.Clear(79, 78, 81, 78);

        // Passagens da tabela da tarefa 8.1: as do sul voltam às Colinas e às Granjas; a
        // do norte (Bosque de Ysmer) fica reservada até a zona existir, com a chegada
        // provisória no meio da passagem sul do Bosque.
        var exits = new List<object>
        {
            Exit(1, "saida_colinas", 36, Size - 2, 8, 2, "colinas-do-vigia", 120, 4, reserved: false),
            Exit(2, "saida_granjas", 116, Size - 2, 8, 2, "granjas-queimadas", 40, 4, reserved: false),
            Exit(3, "saida_bosque", 76, 0, 8, 2, "bosque-de-ysmer", 80, 155, reserved: true),
        };

        // Pontos de monstro (distribuição PROVISÓRIA da tarefa 8.1d, níveis 8 a 10):
        // acólitos do culto nas clareiras das trilhas, com o nível subindo do sul para o
        // norte; guardiões de pedra no anel do santuário e na frente da entrada; o Arauto
        // Cinzento no centro do santuário. Todos ficam fora dos setores vizinhos das
        // chegadas (40, 155), (120, 155) e (80, 4).
        var points = new List<object>
        {
            MonsterPoint(4, "acolitos_trilha_oeste", 40, 100, "acolito-do-culto", quantity: 2, radius: 1, level: 8),
            MonsterPoint(5, "acolitos_trilha_leste", 120, 100, "acolito-do-culto", quantity: 2, radius: 1, level: 8),
            MonsterPoint(6, "acolitos_travessa_sul", 80, 124, "acolito-do-culto", quantity: 2, radius: 1, level: 8),
            MonsterPoint(7, "acolitos_travessa_oeste", 60, 60, "acolito-do-culto", quantity: 2, radius: 1, level: 9),
            MonsterPoint(8, "acolitos_travessa_leste", 100, 60, "acolito-do-culto", quantity: 2, radius: 1, level: 9),
            MonsterPoint(9, "acolitos_trilha_norte", 80, 42, "acolito-do-culto", quantity: 2, radius: 1, level: 10),
            MonsterPoint(10, "guardiao_entrada_oeste", 76, 73, "guardiao-de-pedra", quantity: 1, radius: 0, level: 10),
            MonsterPoint(11, "guardiao_entrada_leste", 84, 73, "guardiao-de-pedra", quantity: 1, radius: 0, level: 10),
            MonsterPoint(12, "guardiao_anel_oeste", 58, 84, "guardiao-de-pedra", quantity: 1, radius: 0, level: 9),
            MonsterPoint(13, "guardiao_anel_leste", 102, 90, "guardiao-de-pedra", quantity: 1, radius: 0, level: 9),
            MonsterPoint(14, "guardiao_anel_sudoeste", 70, 106, "guardiao-de-pedra", quantity: 1, radius: 0, level: 8),
            MonsterPoint(15, "guardiao_anel_sudeste", 90, 106, "guardiao-de-pedra", quantity: 1, radius: 0, level: 8),
            MonsterPoint(16, "arauto_cinzento", 80, 90, "arauto-cinzento", quantity: 1, radius: 0, level: 10),

            // Ponto das missões principais do ato 3 (PROVISÓRIO, tarefa 8.4c): o local do
            // santuário na clareira, logo depois da boca do corredor escondido, fora do muro.
            LocalPoint(17, "local_santuario", 56, 92, "santuario-da-orla", radius: 2),
        };

        // Não é zona segura (decidido no documento da região).
        return map.ToJson(exits, points, nextObjectId: 18);
    }

    public static Obj Property(string name, string type, object value) => new()
    {
        ["name"] = name,
        ["type"] = type,
        ["value"] = value,
    };

    private static Obj Exit(int id, string name, int x, int y, int width, int height, string zone, int destX, int destY, bool reserved)
    {
        var properties = new List<object>
        {
            Property("destino_x", "int", destX),
            Property("destino_y", "int", destY),
            Property("destino_zona", "string", zone),
        };
        if (reserved)
        {
            properties.Add(Property("reservada", "bool", true));
        }

        return new Obj
        {
            ["height"] = height * Tile,
            ["id"] = id,
            ["name"] = name,
            ["properties"] = properties,
            ["rotation"] = 0,
            ["type"] = "",
            ["visible"] = true,
            ["width"] = width * Tile,
            ["x"] = x * Tile,
            ["y"] = y * Tile,
        };
    }

    private static Obj Point(int id, string name, int tileX, int tileY, string type) => new()
    {
        ["height"] = 0,
        ["id"] = id,
        ["name"] = name,
        ["point"] = true,
        ["properties"] = new List<object> { Property("tipo", "string", type) },
        ["rotation"] = 0,
        ["type"] = "",
        ["visible"] = true,
        ["width"] = 0,
        ["x"] = tileX * Tile + Tile / 2,
        ["y"] = tileY * Tile + Tile / 2,
    };

    /// <summary>
    /// Ponto <c>monstro</c> com o id do monstro e as propriedades <c>nivel</c>,
    /// <c>quantidade</c> (omitida quando é 1) e <c>raio</c> (omitido quando é 0),
    /// em ordem alfabética, como o Tiled grava.
    /// </summary>
    private static Obj MonsterPoint(int id, string name, int tileX, int tileY, string monsterId, int quantity, int radius, int level)
    {
        var point = Point(id, name, tileX, tileY, "monstro");
        var properties = new List<object>
        {
            Property("id", "string", monsterId),
            Property("nivel", "int", level),
        };
        if (quantity != 1)
        {
            properties.Add(Property("quantidade", "int", quantity));
        }

        if (radius != 0)
        {
            properties.Add(Property("raio", "int", radius));
        }

        properties.Add(Property("tipo", "string", "monstro"));

        var result = new Obj();
        foreach (var pair in point)
        {
            result[pair.Key] = pair.Key == "properties" ? properties : pair.Value;
        }

        return result;
    }

    /// <summary>
    /// Ponto <c>npc</c> com o id do NPC (de <c>data/npcs.json</c>); as
    /// propriedades em ordem alfabética, como o Tiled grava.
    /// </summary>
    private static Obj NpcPoint(int id, string name, int tileX, int tileY, string npcId)
    {
        var point = Point(id, name, tileX, tileY, "npc");
        var properties = new List<object>
        {
            Property("id", "string", npcId),
            Property("tipo", "string", "npc"),
        };

        var result = new Obj();
        foreach (var pair in point)
        {
            result[pair.Key] = pair.Key == "properties" ? properties : pair.Value;
        }

        return result;
    }

    /// <summary>
    /// Ponto <c>local</c> com o id do local (dos objetivos <c>ir_ate</c> de
    /// <c>data/quests.json</c>) e o raio de chegada (omitido quando é 0); as
    /// propriedades em ordem alfabética, como o Tiled grava.
    /// </summary>
    private static Obj LocalPoint(int id, string name, int tileX, int tileY, string localId, int radius)
    {
        var point = Point(id, name, tileX, tileY, "local");
        var properties = new List<object>
        {
            Property("id", "string", localId),
        };
        if (radius != 0)
        {
            properties.Add(Property("raio", "int", radius));
        }

        properties.Add(Property("tipo", "string", "local"));

        var result = new Obj();
        foreach (var pair in point)
        {
            result[pair.Key] = pair.Key == "properties" ? properties : pair.Value;
        }

        return result;
    }

    /// <summary>
    /// Ponto <c>coleta</c> com o id do item (do tipo <c>missao</c>, de
    /// <c>data/items.json</c>) e o reaparecimento em segundos; as propriedades
    /// em ordem alfabética, como o Tiled grava.
    /// </summary>
    private static Obj GatherPoint(int id, string name, int tileX, int tileY, string itemId, int respawnSeconds)
    {
        var point = Point(id, name, tileX, tileY, "coleta");
        var properties = new List<object>
        {
            Property("id", "string", itemId),
            Property("reaparecimento", "int", respawnSeconds),
            Property("tipo", "string", "coleta"),
        };

        var result = new Obj();
        foreach (var pair in point)
        {
            result[pair.Key] = pair.Key == "properties" ? properties : pair.Value;
        }

        return result;
    }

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

/// <summary>As três camadas de tiles de um rascunho de 160×160.</summary>
sealed class DraftMap
{
    public int[,] Ground { get; } = new int[Draft.Size, Draft.Size];
    public int[,] Decoration { get; } = new int[Draft.Size, Draft.Size];
    public int[,] Collision { get; } = new int[Draft.Size, Draft.Size];

    public void Fill(int[,] layer, int x0, int y0, int x1, int y1, int gid)
    {
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                layer[y, x] = gid;
            }
        }
    }

    /// <summary>Obstáculo na decoração, com o mesmo GID na colisão.</summary>
    public void Block(int x0, int y0, int x1, int y1, int gid)
    {
        Fill(Decoration, x0, y0, x1, y1, gid);
        Fill(Collision, x0, y0, x1, y1, gid);
    }

    /// <summary>Contorno de 1 tile de obstáculo.</summary>
    public void Outline(int x0, int y0, int x1, int y1, int gid)
    {
        Block(x0, y0, x1, y0, gid);
        Block(x0, y1, x1, y1, gid);
        Block(x0, y0, x0, y1, gid);
        Block(x1, y0, x1, y1, gid);
    }

    /// <summary>Tira obstáculo da decoração e da colisão (falhas e portões).</summary>
    public void Clear(int x0, int y0, int x1, int y1) => Block(x0, y0, x1, y1, 0);

    /// <summary>Mapa completo; <paramref name="safe"/> grava a propriedade <c>segura</c> = true.</summary>
    public Obj ToJson(List<object> exits, List<object> points, int nextObjectId, bool safe = false) => new()
    {
        ["compressionlevel"] = -1,
        ["height"] = Draft.Size,
        ["infinite"] = false,
        ["layers"] = new List<object>
        {
            TileLayer(1, "chao", Ground, visible: true, opacity: "1"),
            TileLayer(2, "decoracao", Decoration, visible: true, opacity: "1"),
            TileLayer(3, "colisao", Collision, visible: false, opacity: "0.5"),
            ObjectLayer(4, "saidas", exits),
            ObjectLayer(5, "pontos", points),
        },
        ["nextlayerid"] = 6,
        ["nextobjectid"] = nextObjectId,
        ["orientation"] = "orthogonal",
        ["properties"] = safe
            ? new List<object> { Draft.Property("provisorio", "bool", true), Draft.Property("segura", "bool", true) }
            : new List<object> { Draft.Property("provisorio", "bool", true) },
        ["renderorder"] = "right-down",
        ["tiledversion"] = "1.10.2",
        ["tileheight"] = Draft.Tile,
        ["tilesets"] = new List<object>
        {
            new Obj { ["firstgid"] = 1, ["source"] = "../tilesets/provisorio.tsj" },
        },
        ["tilewidth"] = Draft.Tile,
        ["type"] = "map",
        ["version"] = "1.10",
        ["width"] = Draft.Size,
    };

    private static Obj TileLayer(int id, string name, int[,] tiles, bool visible, string opacity) => new()
    {
        ["data"] = new Rows(tiles),
        ["height"] = Draft.Size,
        ["id"] = id,
        ["name"] = name,
        ["opacity"] = new RawNumber(opacity),
        ["type"] = "tilelayer",
        ["visible"] = visible,
        ["width"] = Draft.Size,
        ["x"] = 0,
        ["y"] = 0,
    };

    private static Obj ObjectLayer(int id, string name, List<object> objects) => new()
    {
        ["draworder"] = "topdown",
        ["id"] = id,
        ["name"] = name,
        ["objects"] = objects,
        ["opacity"] = 1,
        ["type"] = "objectgroup",
        ["visible"] = true,
        ["x"] = 0,
        ["y"] = 0,
    };
}

/// <summary>Objeto JSON com as chaves na ordem de inserção.</summary>
sealed class Obj : List<KeyValuePair<string, object>>
{
    public object this[string key]
    {
        set => Add(new KeyValuePair<string, object>(key, value));
    }
}

/// <summary>Grade de tiles escrita com uma linha do mapa por linha do arquivo.</summary>
sealed record Rows(int[,] Tiles);

/// <summary>Número já formatado (por exemplo, 0.5).</summary>
sealed record RawNumber(string Text);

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
            case Rows rows:
                WriteRows(sb, rows.Tiles, depth);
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
            case RawNumber raw:
                sb.Append(raw.Text);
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

    private static void WriteRows(StringBuilder sb, int[,] tiles, int depth)
    {
        var height = tiles.GetLength(0);
        var width = tiles.GetLength(1);
        sb.Append("[\n");
        for (var y = 0; y < height; y++)
        {
            Indent(sb, depth + 1);
            for (var x = 0; x < width; x++)
            {
                sb.Append(tiles[y, x].ToString(CultureInfo.InvariantCulture));
                if (x < width - 1)
                {
                    sb.Append(", ");
                }
            }

            sb.Append(y < height - 1 ? ",\n" : "\n");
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
