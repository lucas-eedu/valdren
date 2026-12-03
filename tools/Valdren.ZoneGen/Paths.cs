namespace Valdren.ZoneGen;

/// <summary>Alvo da rede de caminhos: célula e nome para as mensagens.</summary>
public sealed record PathTarget(string Label, int X, int Y);

/// <summary>Trecho contínuo de um traçado sobre água (índices inclusivos na linha).</summary>
public sealed record WaterRun(int Line, int Start, int End);

/// <summary>Traçados da rede de caminhos, com a largura de cada célula.</summary>
public sealed class PathPlan
{
    /// <summary>Traçados, cada um do alvo até a rede já feita.</summary>
    public List<IReadOnlyList<(int X, int Y)>> Lines { get; } = new();

    /// <summary>Largura de cada célula de cada traçado.</summary>
    public List<int[]> Widths { get; } = new();
}

/// <summary>
/// Rede de caminhos: liga os alvos (entrada, saídas e pontos de NPC,
/// renascimento, local e coleta) por um traçado de custo mínimo, com
/// curvas por ruído, e o alarga para 2 ou 3 tiles.
/// </summary>
public static class Paths
{
    private const ulong ChannelCurve = 0xA00;
    private const ulong ChannelWidth = 0xB00;
    private const long StepUnit = 1000;

    private static readonly (int Dx, int Dy)[] Steps = { (0, -1), (1, 0), (0, 1), (-1, 0) };

    /// <summary>Tipos de ponto que são alvo de caminho (além da primeira entrada).</summary>
    public static readonly IReadOnlyList<string> TargetTypes = new[] { "renascimento", "npc", "local", "coleta" };

    /// <summary>
    /// Alvos na ordem da rede: o primeiro ponto <c>entrada</c>, cada saída (a
    /// célula do meio do lado voltado para dentro do mapa) e os pontos de
    /// <see cref="TargetTypes"/>. Alvos dentro de área reservada de carimbo
    /// ficam de fora (o carimbo traz o próprio chão).
    /// </summary>
    public static List<PathTarget> Targets(ZoneConfig config, Mask reserved)
    {
        var targets = new List<PathTarget>();
        var entry = config.Points.FirstOrDefault(p => p.Type == "entrada");
        if (entry is not null)
        {
            targets.Add(new PathTarget($"o ponto '{entry.Name}'", entry.X, entry.Y));
        }

        foreach (var exit in config.Exits)
        {
            var (x, y) = ExitInnerCell(exit, config.Width, config.Height);
            targets.Add(new PathTarget($"a saída '{exit.Name}'", x, y));
        }

        foreach (var point in config.Points)
        {
            if (TargetTypes.Contains(point.Type))
            {
                targets.Add(new PathTarget($"o ponto '{point.Name}'", point.X, point.Y));
            }
        }

        return targets.Where(t => !reserved[t.X, t.Y]).ToList();
    }

    /// <summary>Célula do meio do lado da saída voltado para dentro do mapa.</summary>
    public static (int X, int Y) ExitInnerCell(ExitConfig exit, int width, int height)
    {
        var midX = exit.X + (exit.Width / 2);
        var midY = exit.Y + (exit.Height / 2);
        if (exit.Y + exit.Height == height)
        {
            return (midX, exit.Y);
        }

        if (exit.Y == 0)
        {
            return (midX, exit.Y + exit.Height - 1);
        }

        if (exit.X + exit.Width == width)
        {
            return (exit.X, midY);
        }

        if (exit.X == 0)
        {
            return (exit.X + exit.Width - 1, midY);
        }

        return (midX, midY);
    }

    /// <summary>
    /// Traça a rede: começa no primeiro alvo e liga cada alvo seguinte à
    /// célula mais próxima da rede já feita, com vizinhança de 4. Custo de
    /// passo <c>1 + pesoCurva × ruído</c>, mais <c>custoAgua</c> na água;
    /// borda de platô fora das rampas, área de carimbo e retângulo de outra
    /// saída são proibidos. Desempate fixo: menor custo, menor y, menor x.
    /// </summary>
    /// <exception cref="GenerationException">Um alvo não tem caminho possível.</exception>
    public static PathPlan Trace(ZoneConfig config, PathSettings settings, ulong seed, Mask water, Mask collision, Mask reserved, IReadOnlyList<PathTarget> targets)
    {
        var plan = new PathPlan();
        var width = config.Width;
        var height = config.Height;
        var network = new Mask(width, height);
        if (targets.Count == 0)
        {
            return plan;
        }

        network[targets[0].X, targets[0].Y] = true;
        var near = collision.Dilate(1);
        for (var t = 1; t < targets.Count; t++)
        {
            var target = targets[t];
            if (network[target.X, target.Y])
            {
                continue;
            }

            var own = config.Exits.FirstOrDefault(e => Inside(e, target.X, target.Y));
            bool Forbidden(int x, int y, bool strict) =>
                collision[x, y] || reserved[x, y] || (strict && near[x, y])
                || config.Exits.Any(e => !ReferenceEquals(e, own) && Inside(e, x, y));

            var line = DijkstraToNetwork(target, network, water, settings, seed, (x, y) => Forbidden(x, y, strict: true))
                ?? DijkstraToNetwork(target, network, water, settings, seed, (x, y) => Forbidden(x, y, strict: false))
                ?? throw new GenerationException($"{target.Label} no tile ({target.X}, {target.Y}) não tem caminho de terra possível até a rede de caminhos.");

            var widths = new int[line.Count];
            var span = settings.MaxWidth - settings.MinWidth + 1;
            for (var j = 0; j < line.Count; j++)
            {
                var n = Noise.Fractal1D(j + (1000.0 * plan.Lines.Count), settings.WidthScale, 2, seed, ChannelWidth);
                widths[j] = Math.Min(settings.MaxWidth, settings.MinWidth + (int)Math.Floor(n * span));
            }

            foreach (var (x, y) in line)
            {
                network[x, y] = true;
            }

            plan.Lines.Add(line);
            plan.Widths.Add(widths);
        }

        return plan;
    }

    /// <summary>
    /// Faixa do caminho: em cada célula do traçado, um quadrado da largura
    /// dela. Fora da água, o quadrado é deslocado até caber sem água nem
    /// célula proibida (primeiro o centrado; depois, se não couber, um de
    /// 2×2); na água, fica centrado (o cruzamento vira ponte ou vau).
    /// </summary>
    public static Mask Band(PathPlan plan, Mask water, Mask forbidden)
    {
        var band = new Mask(water.Width, water.Height);
        for (var l = 0; l < plan.Lines.Count; l++)
        {
            var line = plan.Lines[l];
            for (var j = 0; j < line.Count; j++)
            {
                var (x, y) = line[j];
                var w = plan.Widths[l][j];
                if (water[x, y])
                {
                    var low = -((w - 1) / 2);
                    for (var dy = low; dy < low + w; dy++)
                    {
                        for (var dx = low; dx < low + w; dx++)
                        {
                            if (water.Inside(x + dx, y + dy) && !forbidden[x + dx, y + dy])
                            {
                                band[x + dx, y + dy] = true;
                            }
                        }
                    }

                    continue;
                }

                if (!(TrySquare(band, water, forbidden, x, y, w) || TrySquare(band, water, forbidden, x, y, 2)))
                {
                    band[x, y] = true;
                }
            }
        }

        return band;
    }

    /// <summary>Trechos contínuos de cada traçado sobre a água.</summary>
    public static List<WaterRun> Runs(PathPlan plan, Mask water)
    {
        var runs = new List<WaterRun>();
        for (var l = 0; l < plan.Lines.Count; l++)
        {
            var line = plan.Lines[l];
            var start = -1;
            for (var j = 0; j <= line.Count; j++)
            {
                var wet = j < line.Count && water[line[j].X, line[j].Y];
                if (wet && start < 0)
                {
                    start = j;
                }
                else if (!wet && start >= 0)
                {
                    runs.Add(new WaterRun(l, start, j - 1));
                    start = -1;
                }
            }
        }

        return runs;
    }

    private static bool TrySquare(Mask band, Mask water, Mask forbidden, int x, int y, int size)
    {
        var offsets = new List<int> { -((size - 1) / 2) };
        for (var o = -(size - 1); o <= 0; o++)
        {
            if (!offsets.Contains(o))
            {
                offsets.Add(o);
            }
        }

        foreach (var oy in offsets)
        {
            foreach (var ox in offsets)
            {
                var fits = true;
                for (var dy = 0; dy < size && fits; dy++)
                {
                    for (var dx = 0; dx < size && fits; dx++)
                    {
                        var cx = x + ox + dx;
                        var cy = y + oy + dy;
                        fits = water.Inside(cx, cy) && !water[cx, cy] && !forbidden[cx, cy];
                    }
                }

                if (!fits)
                {
                    continue;
                }

                for (var dy = 0; dy < size; dy++)
                {
                    for (var dx = 0; dx < size; dx++)
                    {
                        band[x + ox + dx, y + oy + dy] = true;
                    }
                }

                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Dijkstra (sem heurística) do alvo até a primeira célula da rede
    /// alcançada, que é a mais barata de toda a rede. Devolve o traçado do
    /// alvo até a rede, ou <c>null</c> se a rede não é alcançável.
    /// </summary>
    private static List<(int X, int Y)>? DijkstraToNetwork(PathTarget target, Mask network, Mask water, PathSettings settings, ulong seed, Func<int, int, bool> forbidden)
    {
        var width = network.Width;
        var height = network.Height;
        var cost = new long[width * height];
        Array.Fill(cost, long.MaxValue);
        var previous = new int[width * height];
        Array.Fill(previous, -1);
        var queue = new PriorityQueue<int, (long Cost, int Y, int X)>();
        var start = (target.Y * width) + target.X;
        cost[start] = 0;
        queue.Enqueue(start, (0, target.Y, target.X));
        var waterCost = (long)Math.Round(settings.WaterCost * StepUnit);

        var found = -1;
        while (queue.TryDequeue(out var index, out var priority))
        {
            if (priority.Cost > cost[index])
            {
                continue;
            }

            var x = index % width;
            var y = index / width;
            if (network[x, y])
            {
                found = index;
                break;
            }

            foreach (var (dx, dy) in Steps)
            {
                var nx = x + dx;
                var ny = y + dy;
                if (!network.Inside(nx, ny) || (!network[nx, ny] && forbidden(nx, ny)))
                {
                    continue;
                }

                var step = StepUnit
                    + (long)Math.Round(settings.CurveWeight * StepUnit * Noise.Fractal2D(nx, ny, settings.CurveScale, 2, seed, ChannelCurve))
                    + (water[nx, ny] ? waterCost : 0);
                var next = (ny * width) + nx;
                if (cost[index] + step < cost[next])
                {
                    cost[next] = cost[index] + step;
                    previous[next] = index;
                    queue.Enqueue(next, (cost[next], ny, nx));
                }
            }
        }

        if (found < 0)
        {
            return null;
        }

        var line = new List<(int X, int Y)>();
        for (var at = found; at >= 0; at = previous[at])
        {
            line.Add((at % width, at / width));
        }

        // A cadeia vai da rede ao alvo; a linha fica do alvo até a rede.
        line.Reverse();
        return line;
    }

    private static bool Inside(ExitConfig exit, int x, int y) =>
        x >= exit.X && x < exit.X + exit.Width && y >= exit.Y && y < exit.Y + exit.Height;
}
