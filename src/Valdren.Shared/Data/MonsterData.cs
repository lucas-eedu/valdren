using Valdren.Shared.Combat;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Data;

/// <summary>
/// Monstro, lido de <c>data/monsters.json</c>. Faixas de nível e comportamento
/// da tabela **decidida** de monstros em
/// <c>docs/design/2026-12-01-regiao-campos-de-tharn.md</c>; os números de
/// combate, movimento, percepção, reaparecimento e experiência são
/// provisórios (ver <c>docs/design/2026-12-02-valores-provisorios-monstros.md</c>).
/// </summary>
/// <remarks>
/// Os campos depois de <paramref name="Behavior"/> têm padrão só para quem monta
/// o monstro à mão (testes); o <see cref="GameDataLoader"/> exige todos, menos
/// os opcionais <c>boss</c>, <c>skills</c>, <c>minGroupSize</c>, <c>maxGroupSize</c>, <c>phases</c>,
/// <c>drops</c> e <c>appearance</c>.
/// </remarks>
/// <param name="Id">Id fixo (por exemplo <c>coelho-de-chifre</c>).</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="MinLevel">Menor nível em que aparece (pelo menos 1).</param>
/// <param name="MaxLevel">Maior nível em que aparece (pelo menos <paramref name="MinLevel"/>).</param>
/// <param name="Behavior">Comportamento diante do jogador.</param>
/// <param name="Level1">
/// Atributos no nível 1: vida, ataques, defesas, intervalo e alcance do ataque.
/// Mana e regeneração não são lidas (ver <see cref="StatsAt"/>). Nulo é
/// <see cref="DefaultLevel1"/>.
/// </param>
/// <param name="PerLevel">Ganho de vida, ataques e defesas a cada nível acima do 1; nulo é nenhum.</param>
/// <param name="BasicAttack">Tipo do ataque básico (<c>fisico</c> ou <c>magico</c>).</param>
/// <param name="StepDurationMs">Duração de um passo reto, em milissegundos.</param>
/// <param name="PerceptionRadiusTiles">
/// Raio de percepção do agressivo, em tiles (Chebyshev); 0 é não perceber ninguém.
/// </param>
/// <param name="ChaseRadiusTiles">
/// Distância máxima do ponto de surgimento (Chebyshev) até onde o monstro persegue ou foge.
/// </param>
/// <param name="RespawnMs">Tempo entre a morte e o reaparecimento, em milissegundos.</param>
/// <param name="Experience">
/// Experiência dada no nível 1, a quem causou mais dano ao monstro (ver
/// <c>docs/tecnico/progressao.md</c>).
/// </param>
/// <param name="ExperiencePerLevel">Experiência a mais a cada nível acima do 1.</param>
/// <param name="Boss">
/// Se é um chefe (campo opcional <c>boss</c>; ausente é <c>false</c>). Só
/// chefe serve de alvo de objetivo <c>chefe</c> nas missões.
/// </param>
/// <param name="Skills">
/// Ids das skills de monstro (sem <c>classId</c>, em <c>data/skills.json</c>)
/// que a IA usa, na ordem de preferência (campo opcional <c>skills</c>); nulo
/// é nenhuma. Ver <see cref="SkillIds"/>.
/// </param>
/// <param name="MinGroupSize">
/// Menor <c>quantidade</c> aceita num ponto deste monstro (campo opcional
/// <c>minGroupSize</c>, junto com <paramref name="MaxGroupSize"/>); nulo é sem tamanho de grupo.
/// </param>
/// <param name="MaxGroupSize">Maior <c>quantidade</c> aceita num ponto deste monstro; nulo é sem tamanho de grupo.</param>
/// <param name="Phases">
/// Fases do chefe (campo opcional <c>phases</c>, só em monstro com
/// <c>boss: true</c>), em ordem decrescente de <c>hpPercent</c>; nulo é
/// nenhuma. Ver <c>docs/tecnico/chefes.md</c>.
/// </param>
/// <param name="Drops">
/// Tabela de loot (campo opcional <c>drops</c>): itens que cada elegível do
/// abate sorteia, com chance e quantidade; nulo é nenhum. Ver
/// <c>docs/tecnico/monstros.md</c>. Como as outras listas do registro, entra
/// na igualdade por referência.
/// </param>
/// <param name="Appearance">
/// Aparência desenhada no cliente (campo opcional <c>appearance</c>): boneco
/// em camadas ou criatura em folha própria; nulo é o círculo de cor. Ver
/// <see cref="MonsterAppearance"/>. Como as listas do registro, entra na
/// igualdade por referência (a lista de peças dentro dela).
/// </param>
public sealed record MonsterData(
    string Id,
    string Name,
    int MinLevel,
    int MaxLevel,
    MonsterBehavior Behavior,
    CharacterStats? Level1 = null,
    CharacterStats? PerLevel = null,
    AttackType BasicAttack = AttackType.Physical,
    int StepDurationMs = MonsterData.DefaultStepDurationMs,
    int PerceptionRadiusTiles = 0,
    int ChaseRadiusTiles = MonsterData.DefaultChaseRadiusTiles,
    int RespawnMs = MonsterData.DefaultRespawnMs,
    int Experience = 0,
    int ExperiencePerLevel = 0,
    bool Boss = false,
    IReadOnlyList<string>? Skills = null,
    int? MinGroupSize = null,
    int? MaxGroupSize = null,
    IReadOnlyList<BossPhaseData>? Phases = null,
    IReadOnlyList<MonsterDropData>? Drops = null,
    MonsterAppearance? Appearance = null)
{
    /// <summary>Ids das skills do monstro, na ordem de preferência; vazia sem skills.</summary>
    public IReadOnlyList<string> SkillIds => Skills ?? [];

    /// <summary>Tabela de loot do monstro, na ordem dos dados; vazia sem <c>drops</c> (ver <see cref="Drops"/>).</summary>
    public IReadOnlyList<MonsterDropData> DropList => Drops ?? [];

    /// <summary>Fases do chefe, em ordem decrescente de vida; vazia sem fases (ver <see cref="Phases"/>).</summary>
    public IReadOnlyList<BossPhaseData> PhaseList => Phases ?? [];

    /// <summary>Se o monstro tem tamanho de grupo (os dois campos presentes).</summary>
    public bool HasGroupSize => MinGroupSize is not null && MaxGroupSize is not null;

    /// <summary>Passo padrão de quem monta o monstro à mão, em milissegundos.</summary>
    public const int DefaultStepDurationMs = 300;

    /// <summary>Raio de perseguição padrão de quem monta o monstro à mão, em tiles.</summary>
    public const int DefaultChaseRadiusTiles = 10;

    /// <summary>Reaparecimento padrão de quem monta o monstro à mão, em milissegundos.</summary>
    public const int DefaultRespawnMs = 30000;

    /// <summary>
    /// Atributos do nível 1 de quem monta o monstro à mão sem eles: vida 1,
    /// sem ataque nem defesa, intervalo de 2000 ms e alcance 1.
    /// </summary>
    public static CharacterStats DefaultLevel1 { get; } = new(1, 1, 0, 0, 0, 0, 2000, 1, 0, 0);

    /// <summary>
    /// Atributos do monstro no nível: <c>Level1 + PerLevel × (nível − 1)</c>,
    /// com vida máxima, intervalo e alcance com piso 1 e os demais com piso 0.
    /// A mana máxima é sempre 1 e a regeneração sempre 0: o monstro não tem
    /// mana nem regenera (o <see cref="Vitals"/> exige mana máxima ≥ 1).
    /// </summary>
    /// <param name="level">Nível, pelo menos 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Nível menor que 1.</exception>
    public CharacterStats StatsAt(int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);

        var total = (Level1 ?? DefaultLevel1) + (PerLevel ?? CharacterStats.Zero).Times(level - 1);
        return new CharacterStats(
            Math.Max(1, total.MaxHp),
            1,
            Math.Max(0, total.PhysicalAttack),
            Math.Max(0, total.MagicAttack),
            Math.Max(0, total.PhysicalDefense),
            Math.Max(0, total.MagicDefense),
            Math.Max(1, total.AttackIntervalMs),
            Math.Max(1, total.AttackRangeTiles),
            0,
            0);
    }

    /// <summary>
    /// Experiência dada no nível: <c>Experience + ExperiencePerLevel × (nível − 1)</c>.
    /// É a experiência base do abate, antes da redução por diferença de nível
    /// (ver <c>Valdren.Shared.Progression.ExperienceRules</c>).
    /// </summary>
    /// <param name="level">Nível, pelo menos 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Nível menor que 1.</exception>
    public long ExperienceAt(int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        return Experience + ((long)ExperiencePerLevel * (level - 1));
    }
}
