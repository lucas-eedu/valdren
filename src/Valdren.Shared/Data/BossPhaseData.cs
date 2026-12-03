namespace Valdren.Shared.Data;

/// <summary>
/// Uma fase de chefe, lida do campo opcional <c>phases</c> de
/// <c>data/monsters.json</c> (só em monstro com <c>boss: true</c>). A fase
/// dispara uma vez por luta, quando a vida do chefe chega a
/// <see cref="HpPercent"/>% da máxima ou menos (ver <c>docs/tecnico/chefes.md</c>).
/// </summary>
/// <param name="HpPercent">Limiar da fase, em porcentagem da vida máxima (1 a 99).</param>
/// <param name="SummonMonsterId">
/// Id do monstro chamado (de <c>data/monsters.json</c>, que não é chefe);
/// nulo é fase sem chamado.
/// </param>
/// <param name="SummonCount">Quantos ajudantes chamar (1 a 4); 0 sem chamado.</param>
/// <param name="SummonLevel">Nível dos ajudantes, dentro da faixa do monstro chamado; 0 sem chamado.</param>
/// <param name="SelfSkillId">
/// Skill de alvo <c>proprio</c> da lista <c>skills</c> do chefe que ele usa
/// em si ao entrar na fase; nulo é nenhuma.
/// </param>
public sealed record BossPhaseData(
    int HpPercent,
    string? SummonMonsterId = null,
    int SummonCount = 0,
    int SummonLevel = 0,
    string? SelfSkillId = null)
{
    /// <summary>Se a fase chama ajudantes.</summary>
    public bool HasSummon => SummonMonsterId is not null && SummonCount > 0;
}
