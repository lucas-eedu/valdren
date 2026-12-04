using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Skills;

/// <summary>O que o cliente faz ao apertar a tecla de um espaço da barra.</summary>
public enum SkillBarActionKind
{
    /// <summary>Nada: espaço vazio ou fora da barra.</summary>
    None,

    /// <summary>Manda <c>UseSkill(skill, alvo)</c>.</summary>
    UseOnEntity,

    /// <summary>Entra no modo de mira de área (o clique no chão manda <c>UseSkillAtPoint</c>).</summary>
    StartAreaAim,

    /// <summary>Recusa local, sem mandar nada: skill <c>inimigo</c> sem monstro no alvo.</summary>
    RejectNoTarget,
}

/// <summary>Resultado de apertar a tecla de um espaço da barra.</summary>
/// <param name="Kind">O que fazer.</param>
/// <param name="Skill">Skill do espaço; nula em <see cref="SkillBarActionKind.None"/>.</param>
/// <param name="TargetEntityId">Alvo do <c>UseSkill</c> (só em <see cref="SkillBarActionKind.UseOnEntity"/>).</param>
public readonly record struct SkillBarAction(SkillBarActionKind Kind, SkillData? Skill = null, int TargetEntityId = 0);

/// <summary>
/// Estado da barra de skills do cliente, puro e testável (ver
/// <c>docs/tecnico/mestres-e-barra-de-skills.md</c>): até
/// <see cref="SlotCount"/> espaços com as skills aprendidas em ordem de
/// <see cref="SkillData.RequiredLevel"/> (empate pela ordem do arquivo), as
/// recargas começadas pelos <see cref="SkillUsed"/> do próprio jogador, a
/// falta de mana e a ação de cada tecla. O servidor continua validando tudo.
/// </summary>
public sealed class SkillBar
{
    /// <summary>Quantidade de espaços da barra (teclas 1 a 5).</summary>
    public const int SlotCount = 5;

    private readonly GameData _data;
    private readonly HashSet<string> _learned = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _cooldownEndsMs = new(StringComparer.Ordinal);
    private SkillData[] _slots = [];

    /// <summary>Cria a barra vazia.</summary>
    /// <param name="data">Dados do jogo, para resolver os ids das skills.</param>
    public SkillBar(GameData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = data;
    }

    /// <summary>Skills dos espaços ocupados, na ordem da barra (no máximo <see cref="SlotCount"/>).</summary>
    public IReadOnlyList<SkillData> Slots => _slots;

    /// <summary>Ids das skills aprendidas (inclusive as que não cabem na barra), em ordem ordinal.</summary>
    public IReadOnlyList<string> Learned => _learned.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Troca as aprendidas pelas do <see cref="LearnedSkills"/> e limpa as recargas.</summary>
    /// <param name="skillIds">Ids aprendidos; ids desconhecidos ficam fora da barra.</param>
    public void SetLearned(IEnumerable<string> skillIds)
    {
        ArgumentNullException.ThrowIfNull(skillIds);
        _learned.Clear();
        _cooldownEndsMs.Clear();
        foreach (var id in skillIds)
        {
            _learned.Add(id);
        }

        Rebuild();
    }

    /// <summary>Acrescenta uma skill aprendida (<see cref="SkillLearned"/>).</summary>
    /// <param name="skillId">Id da skill.</param>
    /// <returns><c>false</c> se ela já estava aprendida.</returns>
    public bool AddLearned(string skillId)
    {
        ArgumentNullException.ThrowIfNull(skillId);
        if (!_learned.Add(skillId))
        {
            return false;
        }

        Rebuild();
        return true;
    }

    /// <summary>Skill do espaço; <c>null</c> para espaço vazio ou fora da barra.</summary>
    /// <param name="index">Espaço (0 a <see cref="SlotCount"/> − 1).</param>
    public SkillData? SkillAt(int index) => index >= 0 && index < _slots.Length ? _slots[index] : null;

    /// <summary>
    /// Registra um uso aceito: quando <see cref="SkillUsed.CasterId"/> é a
    /// própria entidade e a skill é conhecida, a recarga vai até agora +
    /// <see cref="SkillData.CooldownMs"/>. Uso de outra entidade é ignorado.
    /// </summary>
    /// <param name="used">A mensagem.</param>
    /// <param name="ownEntityId">Id da entidade do próprio jogador.</param>
    /// <param name="nowMs">Agora, em milissegundos (relógio do cliente).</param>
    /// <returns><c>true</c> se a recarga foi marcada.</returns>
    public bool OnSkillUsed(SkillUsed used, int ownEntityId, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(used);
        if (used.CasterId != ownEntityId || !_data.TryGetSkill(used.SkillId, out var skill))
        {
            return false;
        }

        _cooldownEndsMs[skill.Id] = nowMs + skill.CooldownMs;
        return true;
    }

    /// <summary>Recarga restante da skill, em milissegundos; 0 sem recarga.</summary>
    /// <param name="skillId">Id da skill.</param>
    /// <param name="nowMs">Agora, em milissegundos.</param>
    public long RemainingCooldownMs(string skillId, long nowMs) =>
        _cooldownEndsMs.TryGetValue(skillId, out var end) && end > nowMs ? end - nowMs : 0;

    /// <summary>Segundos restantes da recarga arredondados para cima; 0 sem recarga.</summary>
    /// <param name="skillId">Id da skill.</param>
    /// <param name="nowMs">Agora, em milissegundos.</param>
    public int RemainingCooldownSeconds(string skillId, long nowMs) =>
        (int)((RemainingCooldownMs(skillId, nowMs) + 999) / 1000);

    /// <summary>Falta mana para a skill: mana atual menor que o custo.</summary>
    /// <param name="skill">A skill.</param>
    /// <param name="currentMp">Mana atual (do último <see cref="PlayerStatus"/>).</param>
    public static bool LacksMana(SkillData skill, int currentMp)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return currentMp < skill.ManaCost;
    }

    /// <summary>
    /// O que fazer ao apertar a tecla do espaço. Espaço vazio: nada.
    /// <c>inimigo</c>: com um monstro no alvo, <c>UseSkill</c> nele; sem,
    /// recusa local. <c>aliado</c>: o alvo se for jogador, senão o próprio.
    /// <c>proprio</c>: o próprio. <c>area_no_chao</c>: modo de mira.
    /// </summary>
    /// <param name="index">Espaço (0 a <see cref="SlotCount"/> − 1).</param>
    /// <param name="ownEntityId">Id da entidade do próprio jogador.</param>
    /// <param name="targetId">Alvo escolhido; <c>null</c> sem alvo.</param>
    /// <param name="targetKind">Tipo do alvo; <c>null</c> sem alvo ou desconhecido.</param>
    public SkillBarAction Press(int index, int ownEntityId, int? targetId, EntityKind? targetKind)
    {
        if (SkillAt(index) is not { } skill)
        {
            return new SkillBarAction(SkillBarActionKind.None);
        }

        return skill.TargetType switch
        {
            SkillTargetType.Enemy => targetId is { } enemy && targetKind == EntityKind.Monster
                ? new SkillBarAction(SkillBarActionKind.UseOnEntity, skill, enemy)
                : new SkillBarAction(SkillBarActionKind.RejectNoTarget, skill),
            SkillTargetType.Ally => new SkillBarAction(
                SkillBarActionKind.UseOnEntity,
                skill,
                targetId is { } ally && targetKind == EntityKind.Player ? ally : ownEntityId),
            SkillTargetType.Self => new SkillBarAction(SkillBarActionKind.UseOnEntity, skill, ownEntityId),
            _ => new SkillBarAction(SkillBarActionKind.StartAreaAim, skill),
        };
    }

    private void Rebuild() => _slots = _data.InBarOrder(_learned).Take(SlotCount).ToArray();
}
