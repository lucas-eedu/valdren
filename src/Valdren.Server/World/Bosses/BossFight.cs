using Valdren.Shared.Data;

namespace Valdren.Server.World.Bosses;

/// <summary>
/// Estado de uma luta de chefe, sem rede: as fases já disparadas, os ids dos
/// ajudantes chamados vivos e o próximo lançamento da skill de área (ver
/// <c>docs/tecnico/chefes.md</c>). Zera em <see cref="Reset"/>, quando o
/// chefe volta ao ponto.
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo, sem trava.</remarks>
public sealed class BossFight
{
    private readonly BossPhaseData[] _phases;
    private readonly bool[] _triggered;
    private readonly List<int> _helpers = [];

    /// <summary>Cria a luta com as fases dos dados.</summary>
    /// <param name="phases">Fases do chefe, em ordem decrescente de <c>hpPercent</c>; nulo é nenhuma.</param>
    public BossFight(IReadOnlyList<BossPhaseData>? phases)
    {
        _phases = phases?.ToArray() ?? [];
        _triggered = new bool[_phases.Length];
    }

    /// <summary>Fases do chefe, na ordem dos dados.</summary>
    public IReadOnlyList<BossPhaseData> Phases => _phases;

    /// <summary>Ids dos ajudantes chamados vivos, na ordem do chamado.</summary>
    public IReadOnlyList<int> HelperIds => _helpers;

    /// <summary>
    /// Instante a partir do qual a skill de área pode sair de novo; <c>null</c>
    /// é pronta (a primeira sai logo no começo da luta).
    /// </summary>
    public TimeSpan? NextAreaSkillAt { get; set; }

    /// <summary>Diz se a fase da posição indicada já disparou nesta luta.</summary>
    public bool IsTriggered(int index) => index >= 0 && index < _triggered.Length && _triggered[index];

    /// <summary>
    /// Confere as fases contra a vida atual: cada fase ainda não disparada cujo
    /// limiar foi alcançado (vida ≤ <c>hpPercent</c>% da máxima) dispara agora,
    /// uma vez só na luta. Um golpe que cruza vários limiares dispara todos, na
    /// ordem dos dados.
    /// </summary>
    /// <param name="currentHp">Vida atual.</param>
    /// <param name="maxHp">Vida máxima (pelo menos 1).</param>
    /// <returns>As fases disparadas agora, na ordem dos dados; vazia se nenhuma.</returns>
    public IReadOnlyList<BossPhaseData> CheckPhases(int currentHp, int maxHp)
    {
        if (maxHp <= 0)
        {
            return [];
        }

        List<BossPhaseData>? fired = null;
        for (var i = 0; i < _phases.Length; i++)
        {
            if (_triggered[i] || (long)currentHp * 100 > (long)maxHp * _phases[i].HpPercent)
            {
                continue;
            }

            _triggered[i] = true;
            (fired ??= []).Add(_phases[i]);
        }

        return fired is null ? [] : fired;
    }

    /// <summary>Registra um ajudante chamado.</summary>
    public void AddHelper(int entityId) => _helpers.Add(entityId);

    /// <summary>Tira um ajudante (morto ou sumido).</summary>
    /// <returns><c>false</c> se ele não era ajudante desta luta.</returns>
    public bool RemoveHelper(int entityId) => _helpers.Remove(entityId);

    /// <summary>
    /// Reinício da luta (o chefe voltou ao ponto): todas as fases ficam
    /// disponíveis de novo e a skill de área fica pronta. Os ajudantes não
    /// saem daqui: quem chama os faz sumir e os tira com <see cref="RemoveHelper"/>.
    /// </summary>
    public void Reset()
    {
        Array.Clear(_triggered);
        NextAreaSkillAt = null;
    }
}
