using Valdren.Shared.Dialogs;

namespace Valdren.Server.World;

/// <summary>
/// Valores do movimento por tile numa zona. Os padrões (250 ms por passo reto
/// e fator 1,4 na diagonal) são PROVISÓRIOS e configuráveis: servem ao marco 0
/// e podem mudar quando o movimento for ajustado em jogo.
/// </summary>
public sealed record ZoneOptions
{
    /// <summary>Duração padrão, provisória, de um passo reto, em milissegundos.</summary>
    public const int DefaultStepDurationMs = 250;

    /// <summary>Fator padrão, provisório, da duração do passo diagonal sobre o reto.</summary>
    public const double DefaultDiagonalFactor = 1.4;

    /// <summary>Duração de um passo reto, em milissegundos. Provisória; padrão 250.</summary>
    public int StepDurationMs { get; init; } = DefaultStepDurationMs;

    /// <summary>
    /// Quanto o passo diagonal dura a mais que o reto (multiplicador). Provisório;
    /// padrão 1,4.
    /// </summary>
    public double DiagonalFactor { get; init; } = DefaultDiagonalFactor;

    /// <summary>
    /// Duração de um passo diagonal, em milissegundos inteiros:
    /// <see cref="StepDurationMs"/> vezes <see cref="DiagonalFactor"/>,
    /// arredondado (250 × 1,4 = 350).
    /// </summary>
    public int DiagonalStepDurationMs => (int)Math.Round(StepDurationMs * DiagonalFactor);

    /// <summary>
    /// Lado padrão do setor da área de interesse, em tiles: 16×16, decidido no
    /// plano técnico do primeiro entregável.
    /// </summary>
    public const int DefaultSectorSize = 16;

    /// <summary>
    /// Lado do setor da área de interesse, em tiles. Cada jogador recebe as
    /// mensagens das entidades no próprio setor e nos 8 vizinhos. Padrão 16.
    /// </summary>
    public int SectorSize { get; init; } = DefaultSectorSize;

    /// <summary>
    /// Duração padrão do estado "em combate" depois do último ataque dado ou
    /// recebido, em milissegundos. PROVISÓRIO: 5 s, fixado na issue da tarefa
    /// 3.3 (ver <c>docs/design/2026-12-02-valores-provisorios-combate.md</c>).
    /// </summary>
    public const int DefaultCombatTimeoutMs = 5000;

    /// <summary>
    /// Quanto tempo a entidade continua "em combate" depois do último ataque
    /// dado ou recebido, em milissegundos. PROVISÓRIO; padrão 5000.
    /// </summary>
    public int CombatTimeoutMs { get; init; } = DefaultCombatTimeoutMs;

    /// <summary>
    /// Alcance padrão da conversa com NPC, em tiles (Chebyshev). PROVISÓRIO:
    /// 3, da issue da tarefa 6.1 (ver
    /// <c>docs/design/2026-12-02-valores-provisorios-npcs-e-dialogos.md</c>).
    /// Vem de <see cref="NpcInteraction.RangeTiles"/>, o mesmo alcance que o
    /// cliente usa para a tecla F e a dica "F — Falar".
    /// </summary>
    public const int DefaultNpcInteractRangeTiles = NpcInteraction.RangeTiles;

    /// <summary>
    /// Distância máxima (Chebyshev, sem linha de visão) para abrir e manter
    /// um diálogo com NPC, em tiles. PROVISÓRIO; padrão 3.
    /// </summary>
    public int NpcInteractRangeTiles { get; init; } = DefaultNpcInteractRangeTiles;

    /// <summary>
    /// Ouro por nível do monstro abatido, dividido entre os elegíveis do abate
    /// (ver <c>EconomyRules.GoldShare</c>). Padrão 0: desligado. O servidor
    /// liga com <c>EconomyRules.GoldPerMonsterLevel</c> (PROVISÓRIO, ver
    /// <c>docs/design/2026-12-04-valores-provisorios-lojas.md</c>).
    /// </summary>
    public int GoldPerMonsterLevel { get; init; }

    /// <summary>Confere os valores.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Passo menor ou igual a zero, fator menor que 1 (ou não numérico),
    /// duração diagonal grande demais para milissegundos inteiros, setor
    /// menor ou igual a zero, tempo do estado em combate menor ou igual a zero,
    /// alcance da conversa com NPC menor que 1 ou ouro por nível negativo.
    /// </exception>
    public void Validate()
    {
        if (GoldPerMonsterLevel < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(GoldPerMonsterLevel),
                GoldPerMonsterLevel,
                "O ouro por nível do monstro não pode ser negativo.");
        }

        if (NpcInteractRangeTiles < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(NpcInteractRangeTiles),
                NpcInteractRangeTiles,
                "O alcance da conversa com NPC precisa ser pelo menos 1.");
        }

        if (CombatTimeoutMs <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(CombatTimeoutMs),
                CombatTimeoutMs,
                "O tempo do estado em combate precisa ser maior que zero.");
        }

        if (SectorSize <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(SectorSize),
                SectorSize,
                "O lado do setor precisa ser maior que zero.");
        }

        if (StepDurationMs <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(StepDurationMs),
                StepDurationMs,
                "A duração do passo precisa ser maior que zero.");
        }

        if (!double.IsFinite(DiagonalFactor) || DiagonalFactor < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(DiagonalFactor),
                DiagonalFactor,
                "O fator da diagonal precisa ser um número maior ou igual a 1.");
        }

        if (Math.Round(StepDurationMs * DiagonalFactor) > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(DiagonalFactor),
                DiagonalFactor,
                "A duração do passo diagonal passa do limite de milissegundos inteiros.");
        }
    }
}
