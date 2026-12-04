using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Progression;

/// <summary>
/// Resultado de um ganho de experiência.
/// </summary>
/// <param name="Level">Nível depois do ganho.</param>
/// <param name="Experience">Experiência dentro do nível depois do ganho.</param>
/// <param name="Applied">
/// Se o ganho valeu: <c>false</c> no teto, com a curva vazia ou com quantia
/// ≤ 0 (nada muda e nenhum aviso de ganho sai).
/// </param>
/// <param name="LevelsGained">Quantos níveis subiu (0 se não subiu).</param>
public readonly record struct ExperienceGain(int Level, long Experience, bool Applied, int LevelsGained);

/// <summary>
/// Contas puras da progressão (ver <c>docs/tecnico/progressao.md</c>):
/// experiência de um abate com a redução por diferença de nível, ganho com
/// subida de um ou vários níveis e teto, e perda na morte. Sem relógio, rede
/// nem banco.
/// </summary>
/// <remarks>
/// A experiência é sempre a de dentro do nível atual, de 0 até
/// <c>experienceToNext(nível) − 1</c>; no nível <see cref="StatCalculator.MaxLevel"/>
/// ela fica 0. Com a curva vazia (dados montados à mão nos testes), nada muda.
/// </remarks>
public static class ExperienceRules
{
    /// <summary>
    /// Porcentagem do ganho por diferença de nível (jogador − monstro): índice
    /// 0 para diferença ≤ 2 (inclusive monstro acima), depois 3, 4, 5 e 6 ou
    /// mais. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-02-valores-provisorios-progressao.md</c>.
    /// </summary>
    public static IReadOnlyList<int> ReductionPercents { get; } = [100, 75, 50, 25, 10];

    /// <summary>Maior diferença de nível ainda sem redução. PROVISÓRIO (ver <see cref="ReductionPercents"/>).</summary>
    public const int FreeLevelGap = 2;

    /// <summary>
    /// Porcentagem do ganho contra um monstro do nível dado: 100 até
    /// <see cref="FreeLevelGap"/> níveis abaixo (ou acima, sem bônus), 75, 50 e
    /// 25 para 3, 4 e 5 abaixo, 10 para 6 ou mais.
    /// </summary>
    public static int ReductionPercent(int playerLevel, int monsterLevel)
    {
        var gap = playerLevel - monsterLevel;
        var index = Math.Clamp(gap - FreeLevelGap, 0, ReductionPercents.Count - 1);
        return ReductionPercents[index];
    }

    /// <summary>
    /// Experiência de um abate: a base vezes a porcentagem de
    /// <see cref="ReductionPercent"/>, arredondada para baixo, com mínimo 1
    /// quando a base e a porcentagem são maiores que 0.
    /// </summary>
    /// <param name="baseExperience">Experiência do monstro no nível dele.</param>
    /// <param name="playerLevel">Nível de quem recebe.</param>
    /// <param name="monsterLevel">Nível do monstro.</param>
    public static long KillExperience(long baseExperience, int playerLevel, int monsterLevel)
    {
        if (baseExperience <= 0)
        {
            return 0;
        }

        var percent = ReductionPercent(playerLevel, monsterLevel);
        if (percent <= 0)
        {
            return 0;
        }

        return Math.Max(1, baseExperience * percent / 100);
    }

    /// <summary>
    /// Soma a quantia à experiência e sobe de nível enquanto ela alcança o
    /// necessário (vários de uma vez, com a sobra). No teto o ganho é
    /// ignorado e a experiência fica 0; ao chegar no teto, também vira 0.
    /// </summary>
    /// <param name="data">Dados com a curva de níveis.</param>
    /// <param name="level">Nível atual.</param>
    /// <param name="experience">Experiência dentro do nível atual.</param>
    /// <param name="amount">Quantia ganha.</param>
    public static ExperienceGain ApplyGain(GameData data, int level, long experience, long amount)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (data.Levels.Count == 0 || amount <= 0)
        {
            return new ExperienceGain(level, experience, false, 0);
        }

        if (level >= StatCalculator.MaxLevel)
        {
            return new ExperienceGain(level, 0, false, 0);
        }

        var total = Math.Max(0, experience) + amount;
        var newLevel = level;
        while (newLevel < StatCalculator.MaxLevel)
        {
            var needed = data.ExperienceToNext(newLevel);
            if (needed <= 0 || total < needed)
            {
                break;
            }

            total -= needed;
            newLevel++;
        }

        if (newLevel >= StatCalculator.MaxLevel)
        {
            total = 0;
        }

        return new ExperienceGain(newLevel, total, true, newLevel - level);
    }

    /// <summary>
    /// Experiência perdida ao morrer:
    /// <c>floor(experienceToNext(nível) × deathLossPercent(nível) / 100)</c>,
    /// limitada à experiência atual (nunca negativa, nunca cai de nível). No
    /// teto e com a curva vazia, 0. O <paramref name="multiplierPercent"/>
    /// multiplica a porcentagem do nível (200 dobra, na morte com karma; ver
    /// <c>docs/tecnico/pvp.md</c>), com o mesmo limite.
    /// </summary>
    /// <param name="data">Dados com a curva de níveis.</param>
    /// <param name="level">Nível atual.</param>
    /// <param name="experience">Experiência dentro do nível atual.</param>
    /// <param name="multiplierPercent">Multiplicador da porcentagem, em porcentagem; padrão 100 (sem mudança).</param>
    public static long DeathLoss(GameData data, int level, long experience, int multiplierPercent = 100)
    {
        ArgumentNullException.ThrowIfNull(data);

        if (level >= StatCalculator.MaxLevel || experience <= 0)
        {
            return 0;
        }

        var loss = (long)data.ExperienceToNext(level) * data.DeathLossPercent(level) * Math.Max(0, multiplierPercent) / 10_000;
        return Math.Clamp(loss, 0, experience);
    }
}
