using Valdren.Shared.Combat;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Data;

/// <summary>
/// Tipo de alvo de uma skill (campo <c>targetType</c>; nomes no JSON em
/// <see cref="GameDataLoader.TargetTypeNames"/>, na ordem deste enum).
/// </summary>
public enum SkillTargetType
{
    /// <summary><c>proprio</c>: sempre quem usa; alcance 0.</summary>
    Self,

    /// <summary><c>aliado</c>: um jogador vivo (o próprio ou outro).</summary>
    Ally,

    /// <summary><c>inimigo</c>: um monstro vivo.</summary>
    Enemy,

    /// <summary><c>area_no_chao</c>: um tile do chão; atinge os monstros no raio.</summary>
    GroundArea,
}

/// <summary>
/// Tipo de um efeito de skill (campo <c>type</c> do efeito; nomes no JSON em
/// <see cref="GameDataLoader.EffectTypeNames"/>, na ordem deste enum).
/// </summary>
public enum SkillEffectType
{
    /// <summary><c>dano</c>: tira vida do alvo.</summary>
    Damage,

    /// <summary><c>cura</c>: devolve vida ao alvo, até a máxima.</summary>
    Heal,

    /// <summary><c>buff</c>: modificador de atributo com duração, em aliado.</summary>
    Buff,

    /// <summary><c>debuff</c>: modificador de atributo com duração, em inimigo.</summary>
    Debuff,
}

/// <summary>
/// Atributo mudado por um <c>buff</c> ou <c>debuff</c> (campo <c>stat</c>;
/// nomes no JSON em <see cref="GameDataLoader.ModifiedStatNames"/>, na ordem
/// deste enum). Os dez primeiros são os de <see cref="CharacterStats"/>;
/// <see cref="StepDurationMs"/> é a duração do passo (lentidão).
/// </summary>
public enum ModifiedStat
{
    /// <summary><c>maxHp</c>.</summary>
    MaxHp,

    /// <summary><c>maxMp</c>.</summary>
    MaxMp,

    /// <summary><c>physicalAttack</c>.</summary>
    PhysicalAttack,

    /// <summary><c>magicAttack</c>.</summary>
    MagicAttack,

    /// <summary><c>physicalDefense</c>.</summary>
    PhysicalDefense,

    /// <summary><c>magicDefense</c>.</summary>
    MagicDefense,

    /// <summary><c>attackIntervalMs</c>.</summary>
    AttackIntervalMs,

    /// <summary><c>attackRangeTiles</c>.</summary>
    AttackRangeTiles,

    /// <summary><c>hpRegenTenths</c>.</summary>
    HpRegenTenths,

    /// <summary><c>mpRegenTenths</c>.</summary>
    MpRegenTenths,

    /// <summary><c>stepDurationMs</c>: duração do passo, fora de <see cref="CharacterStats"/>.</summary>
    StepDurationMs,
}

/// <summary>
/// Como o <c>value</c> de um modificador é aplicado (campo <c>mode</c>; nomes
/// no JSON em <see cref="GameDataLoader.ModifierModeNames"/>, na ordem deste enum).
/// </summary>
public enum StatModifierMode
{
    /// <summary><c>valor</c>: soma o valor ao atributo.</summary>
    Value,

    /// <summary><c>porcentagem</c>: soma a porcentagem do atributo base.</summary>
    Percent,
}

/// <summary>
/// Um efeito de skill, lido de <c>effects</c> em <c>data/skills.json</c>. Só
/// os campos do tipo têm sentido: <c>dano</c> usa <see cref="AttackType"/>,
/// <see cref="Power"/> e <see cref="AttackPercent"/>; <c>cura</c> usa
/// <see cref="Power"/> e <see cref="AttackPercent"/>; <c>buff</c> e
/// <c>debuff</c> usam <see cref="Stat"/>, <see cref="Mode"/>,
/// <see cref="Value"/> e <see cref="DurationMs"/>. O comportamento de cada
/// tipo fica no código (ver <c>docs/tecnico/skills.md</c>).
/// </summary>
/// <param name="Type">Tipo do efeito.</param>
/// <param name="AttackType">Tipo do dano (<c>dano</c>).</param>
/// <param name="Power">Valor fixo do dano ou da cura.</param>
/// <param name="AttackPercent">Porcentagem do ataque somada ao dano ou à cura.</param>
/// <param name="Stat">Atributo mudado (<c>buff</c>/<c>debuff</c>).</param>
/// <param name="Mode">Valor ou porcentagem (<c>buff</c>/<c>debuff</c>).</param>
/// <param name="Value">Quanto muda (<c>buff</c>/<c>debuff</c>), diferente de 0.</param>
/// <param name="DurationMs">Duração em milissegundos (<c>buff</c>/<c>debuff</c>).</param>
public sealed record SkillEffectData(
    SkillEffectType Type,
    AttackType AttackType = AttackType.Physical,
    int Power = 0,
    int AttackPercent = 0,
    ModifiedStat Stat = ModifiedStat.MaxHp,
    StatModifierMode Mode = StatModifierMode.Value,
    int Value = 0,
    int DurationMs = 0)
{
    /// <summary>Se o efeito dura (<c>buff</c> ou <c>debuff</c>).</summary>
    public bool HasDuration => Type is SkillEffectType.Buff or SkillEffectType.Debuff;

    /// <summary>O modificador de atributo do efeito (só tem sentido em <c>buff</c>/<c>debuff</c>).</summary>
    public StatModifier Modifier => new(Stat, Mode, Value);
}

/// <summary>
/// Uma skill, lida de <c>data/skills.json</c> (ver
/// <c>docs/tecnico/formato-de-dados.md</c>). Os números são dados; o
/// comportamento de cada tipo de alvo e de efeito fica no código.
/// </summary>
/// <param name="Id">Id fixo.</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="Description">Descrição.</param>
/// <param name="ClassId">
/// Classe que usa a skill (id de <c>data/classes.json</c>); nulo é skill de
/// monstro (campo <c>classId</c> ausente), que nunca é liberada nem ensinada a
/// jogador e só serve à lista <c>skills</c> de <c>data/monsters.json</c>.
/// </param>
/// <param name="RequiredLevel">
/// Nível a partir do qual a classe conhece a skill (1 a 30); não é lido em skill de monstro.
/// </param>
/// <param name="ManaCost">Mana gasta por uso.</param>
/// <param name="CooldownMs">Recarga, em milissegundos, contada a partir do uso.</param>
/// <param name="RangeTiles">Alcance (Chebyshev) até o alvo ou o ponto; 0 em <c>proprio</c>.</param>
/// <param name="TargetType">Tipo de alvo.</param>
/// <param name="AreaRadiusTiles">Raio da área (Chebyshev); só em <c>area_no_chao</c>, 0 nos outros.</param>
/// <param name="Effects">Efeitos, aplicados em ordem.</param>
public sealed record SkillData(
    string Id,
    string Name,
    string Description,
    string? ClassId,
    int RequiredLevel,
    int ManaCost,
    int CooldownMs,
    int RangeTiles,
    SkillTargetType TargetType,
    int AreaRadiusTiles,
    IReadOnlyList<SkillEffectData> Effects)
{
    /// <summary>Skill ofensiva: alvo <c>inimigo</c> ou <c>area_no_chao</c>.</summary>
    public bool IsOffensive => TargetType is SkillTargetType.Enemy or SkillTargetType.GroundArea;

    /// <summary>Skill de monstro: sem classe (<see cref="ClassId"/> nulo).</summary>
    public bool IsMonsterSkill => ClassId is null;

    /// <summary>
    /// Diz se o tipo de efeito serve para o tipo de alvo: <c>proprio</c> e
    /// <c>aliado</c> só aceitam <c>cura</c> e <c>buff</c>; <c>inimigo</c> e
    /// <c>area_no_chao</c> só aceitam <c>dano</c> e <c>debuff</c>.
    /// </summary>
    public static bool Fits(SkillTargetType target, SkillEffectType effect) =>
        target is SkillTargetType.Enemy or SkillTargetType.GroundArea
            ? effect is SkillEffectType.Damage or SkillEffectType.Debuff
            : effect is SkillEffectType.Heal or SkillEffectType.Buff;
}
