using System.Diagnostics.CodeAnalysis;

namespace Valdren.Shared.Appearance;

/// <summary>Animação de uma criatura desenhada com folha própria (fora do formato de camadas do LPC).</summary>
public enum CreatureAnimation
{
    /// <summary>Parado: um quadro, em laço.</summary>
    Idle,

    /// <summary>Andar, em laço.</summary>
    Walk,

    /// <summary>Ataque, uma vez, parando no último quadro.</summary>
    Attack,

    /// <summary>Morte, uma vez, parando no último quadro (nem toda criatura tem).</summary>
    Die,
}

/// <summary>
/// Uma faixa de quadros de uma criatura: os quadros lado a lado numa linha
/// da folha, a partir de (<paramref name="X"/>, <paramref name="Y"/>).
/// </summary>
/// <param name="Path">Caminho relativo a <c>client/assets/provisorio/criaturas/</c>, com <c>/</c>.</param>
/// <param name="X">X do primeiro quadro na imagem, em pixels.</param>
/// <param name="Y">Y da linha na imagem, em pixels.</param>
/// <param name="FrameWidth">Largura de cada quadro, em pixels.</param>
/// <param name="FrameHeight">Altura de cada quadro, em pixels.</param>
/// <param name="Frames">Quantos quadros a faixa tem (pelo menos 1).</param>
/// <param name="FlipH">Se o quadro é espelhado na horizontal (direção desenhada só do outro lado).</param>
/// <param name="FootX">Coluna dos pés dentro do quadro, em pixels (antes do espelho): o centro do quadro.</param>
/// <param name="FootY">Linha dos pés dentro do quadro, em pixels: a base do desenho.</param>
public sealed record CreatureStrip(
    string Path, int X, int Y, int FrameWidth, int FrameHeight, int Frames, bool FlipH, int FootX, int FootY);

/// <summary>
/// A folha de uma criatura: a faixa de cada animação em cada direção e a
/// altura do topo acima dos pés. Os pés ficam em cada faixa
/// (<see cref="CreatureStrip.FootX"/>, <see cref="CreatureStrip.FootY"/>),
/// porque o lobo tem quadros de tamanhos diferentes na frente e no lado.
/// </summary>
/// <param name="Id">Id no catálogo (o valor de <c>creature</c> em <c>data/monsters.json</c>).</param>
/// <param name="Strips">Faixa por animação e direção.</param>
/// <param name="TopAboveFeet">Altura do alto do desenho acima dos pés, em pixels, para o nome e os números de dano.</param>
public sealed record CreatureSheet(
    string Id,
    IReadOnlyDictionary<(CreatureAnimation Animation, SpriteFacing Facing), CreatureStrip> Strips,
    int TopAboveFeet)
{
    /// <summary>A faixa da animação na direção, ou <c>null</c> quando a criatura não tem a animação.</summary>
    public CreatureStrip? StripFor(CreatureAnimation animation, SpriteFacing facing) =>
        Strips.TryGetValue((animation, facing), out var strip) ? strip : null;

    /// <summary>Se a criatura tem a animação (em alguma direção).</summary>
    public bool Has(CreatureAnimation animation) => Strips.Keys.Any(k => k.Animation == animation);

    /// <summary>Todos os caminhos de imagem usados, sem repetir.</summary>
    public IEnumerable<string> Paths => Strips.Values.Select(s => s.Path).Distinct(StringComparer.Ordinal);
}

/// <summary>
/// Catálogo das folhas das criaturas provisórias (#226, #271), com caminhos
/// relativos a <c>client/assets/provisorio/criaturas/</c>. O recorte foi
/// medido nas imagens (caixa dos pixels opacos de cada quadro) e é conferido
/// pelos testes (<c>CreatureSheetsTests</c>). As linhas das folhas seguem a
/// ordem do LPC: cima, esquerda, baixo, direita. Os pés ficam no centro do
/// quadro, na base do desenho; o topo, perto do alto da cabeça. PROVISÓRIO
/// (ver <c>docs/design/2026-12-04-valores-provisorios-sprites-dos-monstros.md</c>).
/// </summary>
public static class CreatureSheets
{
    /// <summary>Id do coelho.</summary>
    public const string Rabbit = "coelho";

    /// <summary>Id do javali.</summary>
    public const string Boar = "javali";

    /// <summary>Id do golem.</summary>
    public const string Golem = "golem";

    /// <summary>Prefixo dos ids do lobo: <c>lobo-1</c> a <c>lobo-6</c>, um por cor da folha.</summary>
    public const string WolfPrefix = "lobo-";

    /// <summary>Quantas cores (folhas) do lobo existem.</summary>
    public const int WolfColors = 6;

    private static readonly SpriteFacing[] Facings =
        [SpriteFacing.Up, SpriteFacing.Left, SpriteFacing.Down, SpriteFacing.Right];

    private static readonly CreatureSheet[] Catalog = [.. Build()];

    private static readonly Dictionary<string, CreatureSheet> ById =
        Catalog.ToDictionary(s => s.Id, StringComparer.Ordinal);

    /// <summary>Todas as folhas, na ordem do catálogo.</summary>
    public static IReadOnlyList<CreatureSheet> All => Catalog;

    /// <summary>Folha pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public static bool TryGet(string? id, [NotNullWhen(true)] out CreatureSheet? sheet)
    {
        if (id is not null && ById.TryGetValue(id, out var found))
        {
            sheet = found;
            return true;
        }

        sheet = null;
        return false;
    }

    private static IEnumerable<CreatureSheet> Build()
    {
        yield return BuildRabbit();
        yield return BuildBoar();
        for (var color = 1; color <= WolfColors; color++)
        {
            yield return BuildWolf(color);
        }

        yield return BuildGolem();
    }

    /// <summary>
    /// Coelho (<c>coelho/rabbit.png</c>, 288×576): 4 quadros × 8 linhas de
    /// 72×72. Linhas 0 a 3: pulo nas 4 direções; 4 a 7: parado. Andar e
    /// ataque usam o pulo (a folha não tem mordida); parado, o quadro 0 das
    /// linhas 4 a 7. Sem morte. Pés na linha 49 (base do desenho parado).
    /// </summary>
    private static CreatureSheet BuildRabbit()
    {
        const string path = "coelho/rabbit.png";
        const int size = 72;
        var strips = new Dictionary<(CreatureAnimation, SpriteFacing), CreatureStrip>();
        foreach (var facing in Facings)
        {
            var row = (int)facing;
            var hop = new CreatureStrip(path, 0, row * size, size, size, 4, false, 36, 49);
            strips[(CreatureAnimation.Walk, facing)] = hop;
            strips[(CreatureAnimation.Attack, facing)] = hop;
            strips[(CreatureAnimation.Idle, facing)] = hop with { Y = (row + 4) * size, Frames = 1 };
        }

        return new CreatureSheet(Rabbit, strips, 26);
    }

    /// <summary>
    /// Javali (<c>javali/</c>): quadros de 64×64, uma linha por direção.
    /// <c>boar-walk.png</c> 4 quadros, <c>boar-attack.png</c> 6,
    /// <c>boar-die.png</c> 4; <c>boar-stand.png</c> é uma linha só, com as 4
    /// direções lado a lado (um quadro cada). Pés: linha 57 de costas, 58 de
    /// frente e 51 de lado (a base do desenho em cada vista).
    /// </summary>
    private static CreatureSheet BuildBoar()
    {
        const int size = 64;
        var strips = new Dictionary<(CreatureAnimation, SpriteFacing), CreatureStrip>();
        foreach (var facing in Facings)
        {
            var row = (int)facing;
            var footY = facing switch
            {
                SpriteFacing.Up => 57,
                SpriteFacing.Down => 58,
                _ => 51,
            };
            strips[(CreatureAnimation.Walk, facing)] =
                new CreatureStrip("javali/boar-walk.png", 0, row * size, size, size, 4, false, 32, footY);
            strips[(CreatureAnimation.Attack, facing)] =
                new CreatureStrip("javali/boar-attack.png", 0, row * size, size, size, 6, false, 32, footY);
            strips[(CreatureAnimation.Die, facing)] =
                new CreatureStrip("javali/boar-die.png", 0, row * size, size, size, 4, false, 32, footY);
            strips[(CreatureAnimation.Idle, facing)] =
                new CreatureStrip("javali/boar-stand.png", row * size, 0, size, size, 1, false, 32, footY);
        }

        return new CreatureSheet(Boar, strips, 45);
    }

    /// <summary>
    /// Lobo (<c>lobo/wolfsheetN.png</c>, 640×384). A metade esquerda tem as
    /// vistas de frente (colunas 0 a 4) e de costas (colunas 5 a 9), em
    /// quadros de 32×64: linha 0 morder (de costas só um quadro, na coluna
    /// 5), linha 1 morrer, linha 2 uivar, linha 3 andar, linha 4 correr. A
    /// metade direita (x 320) tem as vistas de lado, em quadros de 64×32:
    /// virado para a direita, morrer em y 0, uivar em y 64, andar em y 96,
    /// correr em y 128 e morder em y 160; virado para a esquerda, morrer em
    /// y 192, uivar em y 256, andar em y 288, correr em y 320 e morder em
    /// y 352. Parado é o quadro 0 do andar. Uivar e correr não são usados.
    /// </summary>
    private static CreatureSheet BuildWolf(int color)
    {
        var path = $"lobo/wolfsheet{color}.png";
        var strips = new Dictionary<(CreatureAnimation, SpriteFacing), CreatureStrip>();

        CreatureStrip Front(int column, int row, int frames, SpriteFacing facing) =>
            new(path, column * 32, row * 64, 32, 64, frames, false, 16, facing == SpriteFacing.Up ? 60 : 62);
        CreatureStrip Side(int y, int frames) => new(path, 320, y, 64, 32, frames, false, 32, 31);

        strips[(CreatureAnimation.Walk, SpriteFacing.Down)] = Front(0, 3, 5, SpriteFacing.Down);
        strips[(CreatureAnimation.Walk, SpriteFacing.Up)] = Front(5, 3, 5, SpriteFacing.Up);
        strips[(CreatureAnimation.Walk, SpriteFacing.Right)] = Side(96, 5);
        strips[(CreatureAnimation.Walk, SpriteFacing.Left)] = Side(288, 5);

        strips[(CreatureAnimation.Attack, SpriteFacing.Down)] = Front(0, 0, 5, SpriteFacing.Down);
        strips[(CreatureAnimation.Attack, SpriteFacing.Up)] = Front(5, 0, 1, SpriteFacing.Up);
        strips[(CreatureAnimation.Attack, SpriteFacing.Right)] = Side(160, 5);
        strips[(CreatureAnimation.Attack, SpriteFacing.Left)] = Side(352, 5);

        strips[(CreatureAnimation.Die, SpriteFacing.Down)] = Front(0, 1, 4, SpriteFacing.Down);
        strips[(CreatureAnimation.Die, SpriteFacing.Up)] = Front(5, 1, 4, SpriteFacing.Up);
        strips[(CreatureAnimation.Die, SpriteFacing.Right)] = Side(0, 4);
        strips[(CreatureAnimation.Die, SpriteFacing.Left)] = Side(192, 4);

        foreach (var facing in Facings)
        {
            strips[(CreatureAnimation.Idle, facing)] = strips[(CreatureAnimation.Walk, facing)] with { Frames = 1 };
        }

        return new CreatureSheet(WolfPrefix + color, strips, 56);
    }

    /// <summary>
    /// Golem (<c>golem/</c>): <c>golem-walk.png</c> 7 quadros × 4 linhas de
    /// 64×64; <c>golem-atk.png</c> 7 quadros × 4 linhas de 64×96 (o braço
    /// erguido passa do quadro de 64); <c>golem-die.png</c> 7 quadros × 2
    /// linhas de 64×64, as duas vistas de frente (a linha 1 com só 6
    /// quadros desenhados). Sem linha própria para costas e lados: a frente
    /// (linha 0) vale para baixo, esquerda e direita, e a linha 1, a outra
    /// queda, para cima. Pés: no andar, linha 59 de frente e de costas e 61
    /// de lado; no ataque, 90 e 93; na morte, 58. Maior que um tile, fica
    /// ancorado pela base.
    /// </summary>
    private static CreatureSheet BuildGolem()
    {
        const int size = 64;
        var strips = new Dictionary<(CreatureAnimation, SpriteFacing), CreatureStrip>();
        foreach (var facing in Facings)
        {
            var row = (int)facing;
            var side = facing is SpriteFacing.Left or SpriteFacing.Right;
            var walk = new CreatureStrip("golem/golem-walk.png", 0, row * size, size, size, 7, false, 32, side ? 61 : 59);
            strips[(CreatureAnimation.Walk, facing)] = walk;
            strips[(CreatureAnimation.Idle, facing)] = walk with { Frames = 1 };
            strips[(CreatureAnimation.Attack, facing)] =
                new CreatureStrip("golem/golem-atk.png", 0, row * 96, size, 96, 7, false, 32, side ? 93 : 90);
            strips[(CreatureAnimation.Die, facing)] = facing == SpriteFacing.Up
                ? new CreatureStrip("golem/golem-die.png", 0, size, size, size, 6, false, 32, 58)
                : new CreatureStrip("golem/golem-die.png", 0, 0, size, size, 7, false, 32, 58);
        }

        return new CreatureSheet(Golem, strips, 60);
    }
}
