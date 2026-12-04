using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.ActionBar;

/// <summary>O que o cliente faz ao apertar a tecla (ou clicar) num espaço da barra.</summary>
public enum ActionBarActionKind
{
    /// <summary>Nada: espaço vazio, fora da barra ou com id desconhecido.</summary>
    None,

    /// <summary>Manda <c>UseSkill(skill, alvo)</c>.</summary>
    UseOnEntity,

    /// <summary>Entra no modo de mira de área (o clique no chão manda <c>UseSkillAtPoint</c>).</summary>
    StartAreaAim,

    /// <summary>Recusa local, sem mandar nada: skill <c>inimigo</c> sem monstro no alvo.</summary>
    RejectNoTarget,

    /// <summary>Manda <c>UseItem(item)</c>.</summary>
    UseItem,

    /// <summary>Recusa local, sem mandar nada: consumível com contador 0.</summary>
    RejectNoItem,
}

/// <summary>Resultado de apertar a tecla de um espaço da barra.</summary>
/// <param name="Kind">O que fazer.</param>
/// <param name="Skill">Skill do espaço; nula sem skill.</param>
/// <param name="TargetEntityId">Alvo do <c>UseSkill</c> (só em <see cref="ActionBarActionKind.UseOnEntity"/>).</param>
/// <param name="ItemId">Item do espaço (só em <see cref="ActionBarActionKind.UseItem"/> e <see cref="ActionBarActionKind.RejectNoItem"/>).</param>
public readonly record struct ActionBarAction(
    ActionBarActionKind Kind, SkillData? Skill = null, int TargetEntityId = 0, string? ItemId = null);

/// <summary>
/// Espelho, no cliente, da barra de ação do próprio personagem, puro e
/// testável (ver <c>docs/tecnico/barra-de-acao.md</c>): os 24 espaços (do
/// <see cref="ActionBarState"/> e de cada <see cref="ActionBarSlotChanged"/>),
/// as skills aprendidas (do <see cref="LearnedSkills"/> e do
/// <see cref="SkillLearned"/>, para o livro de skills), as recargas de skill
/// (pelos <see cref="SkillUsed"/> do próprio jogador) e de item (pelo
/// <see cref="ItemUsed"/>), a falta de mana e a ação de cada espaço. O
/// servidor continua validando tudo; a tela só muda com as respostas dele.
/// </summary>
public sealed class ClientActionBar
{
    private readonly GameData _data;
    private readonly ActionBarEntry[] _slots = new ActionBarEntry[ActionBar.SlotCount];
    private readonly HashSet<string> _learned = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (long End, long Total)> _skillCooldowns = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (long End, long Total)> _itemCooldowns = new(StringComparer.Ordinal);

    /// <summary>Cria a barra vazia.</summary>
    /// <param name="data">Dados do jogo, para resolver os ids.</param>
    public ClientActionBar(GameData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        _data = data;
        ClearSlots();
    }

    /// <summary>Ids das skills aprendidas, em ordem ordinal.</summary>
    public IReadOnlyList<string> Learned => _learned.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Se a skill foi aprendida.</summary>
    public bool IsLearned(string? skillId) => skillId is not null && _learned.Contains(skillId);

    /// <summary>Conteúdo do espaço; vazio fora da barra.</summary>
    public ActionBarEntry SlotAt(int slot) => ActionBar.IsValidSlot(slot) ? _slots[slot] : ActionBarEntry.EmptyAt(slot);

    /// <summary>Skill do espaço; <c>null</c> para espaço vazio, de item ou com id desconhecido.</summary>
    public SkillData? SkillAt(int slot) =>
        SlotAt(slot) is { Kind: ActionBarSlotKind.Skill } entry && _data.TryGetSkill(entry.RefId, out var skill) ? skill : null;

    /// <summary>Item do espaço; <c>null</c> para espaço vazio, de skill ou com id desconhecido.</summary>
    public ItemData? ItemAt(int slot) =>
        SlotAt(slot) is { Kind: ActionBarSlotKind.Item } entry && _data.TryGetItem(entry.RefId, out var item) ? item : null;

    /// <summary>Troca a barra inteira pela recebida; espaço fora do intervalo é ignorado.</summary>
    public void Apply(ActionBarState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ClearSlots();
        foreach (var entry in state.Slots ?? [])
        {
            if (entry is not null)
            {
                Set(entry.Slot, entry.Kind, entry.RefId, entry.AutoUse);
            }
        }
    }

    /// <summary>Troca um espaço; espaço fora do intervalo é ignorado.</summary>
    /// <returns><c>true</c> se o espaço é da barra.</returns>
    public bool Apply(ActionBarSlotChanged change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return Set(change.Slot, change.Kind, change.RefId, change.AutoUse);
    }

    /// <summary>Troca as aprendidas pelas do <see cref="LearnedSkills"/> e limpa as recargas de skill.</summary>
    public void SetLearned(IEnumerable<string> skillIds)
    {
        ArgumentNullException.ThrowIfNull(skillIds);
        _learned.Clear();
        _skillCooldowns.Clear();
        foreach (var id in skillIds)
        {
            _learned.Add(id);
        }
    }

    /// <summary>Acrescenta uma skill aprendida (<see cref="SkillLearned"/>).</summary>
    /// <returns><c>false</c> se ela já estava aprendida.</returns>
    public bool AddLearned(string skillId)
    {
        ArgumentNullException.ThrowIfNull(skillId);
        return _learned.Add(skillId);
    }

    /// <summary>
    /// Registra um uso de skill aceito: quando <see cref="SkillUsed.CasterId"/>
    /// é a própria entidade e a skill é conhecida, a recarga vai até agora +
    /// <see cref="SkillData.CooldownMs"/>. Uso de outra entidade é ignorado.
    /// </summary>
    /// <returns><c>true</c> se a recarga foi marcada.</returns>
    public bool OnSkillUsed(SkillUsed used, int ownEntityId, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(used);
        if (used.CasterId != ownEntityId || !_data.TryGetSkill(used.SkillId, out var skill))
        {
            return false;
        }

        _skillCooldowns[skill.Id] = (nowMs + skill.CooldownMs, skill.CooldownMs);
        return true;
    }

    /// <summary>Registra o uso de um consumível (<see cref="ItemUsed"/>): a recarga do item vai até agora + a recebida.</summary>
    /// <returns><c>false</c> com id vazio.</returns>
    public bool OnItemUsed(ItemUsed used, long nowMs)
    {
        ArgumentNullException.ThrowIfNull(used);
        if (string.IsNullOrEmpty(used.ItemId))
        {
            return false;
        }

        var total = Math.Max(0, used.CooldownMs);
        _itemCooldowns[used.ItemId] = (nowMs + total, total);
        return true;
    }

    /// <summary>Recarga restante da skill, em milissegundos; 0 sem recarga.</summary>
    public long RemainingCooldownMs(string skillId, long nowMs) => Remaining(_skillCooldowns, skillId, nowMs);

    /// <summary>Segundos restantes da recarga da skill arredondados para cima; 0 sem recarga.</summary>
    public int RemainingCooldownSeconds(string skillId, long nowMs) =>
        CooldownSweep.Seconds(RemainingCooldownMs(skillId, nowMs));

    /// <summary>Recarga restante do item, em milissegundos; 0 sem recarga.</summary>
    public long RemainingItemCooldownMs(string itemId, long nowMs) => Remaining(_itemCooldowns, itemId, nowMs);

    /// <summary>Recarga restante do conteúdo do espaço, em milissegundos; 0 sem recarga ou vazio.</summary>
    public long SlotRemainingMs(int slot, long nowMs) => SlotAt(slot) switch
    {
        { Kind: ActionBarSlotKind.Skill } e => RemainingCooldownMs(e.RefId, nowMs),
        { Kind: ActionBarSlotKind.Item } e => RemainingItemCooldownMs(e.RefId, nowMs),
        _ => 0,
    };

    /// <summary>Fração escurecida da recarga do espaço (ver <see cref="CooldownSweep.Fraction"/>).</summary>
    public float SlotCooldownFraction(int slot, long nowMs)
    {
        var entry = SlotAt(slot);
        var table = entry.Kind switch
        {
            ActionBarSlotKind.Skill => _skillCooldowns,
            ActionBarSlotKind.Item => _itemCooldowns,
            _ => null,
        };
        if (table is null || !table.TryGetValue(entry.RefId, out var cooldown))
        {
            return 0f;
        }

        return CooldownSweep.Fraction(cooldown.End - nowMs, cooldown.Total);
    }

    /// <summary>Falta mana para a skill: mana atual menor que o custo.</summary>
    public static bool LacksMana(SkillData skill, int currentMp)
    {
        ArgumentNullException.ThrowIfNull(skill);
        return currentMp < skill.ManaCost;
    }

    /// <summary>Se o espaço tem uma skill para a qual falta mana.</summary>
    public bool SlotLacksMana(int slot, int currentMp) => SkillAt(slot) is { } skill && LacksMana(skill, currentMp);

    /// <summary>
    /// O que fazer ao apertar a tecla do espaço. Vazio ou id desconhecido:
    /// nada. Skill <c>inimigo</c>: com um monstro no alvo, <c>UseSkill</c>
    /// nele; sem, recusa local. <c>aliado</c>: o alvo se for jogador, senão o
    /// próprio. <c>proprio</c>: o próprio. <c>area_no_chao</c>: modo de mira.
    /// Consumível: <c>UseItem</c>, ou a recusa local com contador 0.
    /// </summary>
    /// <param name="slot">Espaço (0 a 23).</param>
    /// <param name="ownEntityId">Id da entidade do próprio jogador.</param>
    /// <param name="targetId">Alvo escolhido; <c>null</c> sem alvo.</param>
    /// <param name="targetKind">Tipo do alvo; <c>null</c> sem alvo ou desconhecido.</param>
    /// <param name="itemCount">Quantidade do item no inventário (só conta em espaço de item).</param>
    public ActionBarAction Press(int slot, int ownEntityId, int? targetId, EntityKind? targetKind, int itemCount = 0)
    {
        if (ItemAt(slot) is { } item)
        {
            return itemCount > 0
                ? new ActionBarAction(ActionBarActionKind.UseItem, ItemId: item.Id)
                : new ActionBarAction(ActionBarActionKind.RejectNoItem, ItemId: item.Id);
        }

        if (SkillAt(slot) is not { } skill)
        {
            return new ActionBarAction(ActionBarActionKind.None);
        }

        return skill.TargetType switch
        {
            SkillTargetType.Enemy => targetId is { } enemy && targetKind == EntityKind.Monster
                ? new ActionBarAction(ActionBarActionKind.UseOnEntity, skill, enemy)
                : new ActionBarAction(ActionBarActionKind.RejectNoTarget, skill),
            SkillTargetType.Ally => new ActionBarAction(
                ActionBarActionKind.UseOnEntity,
                skill,
                targetId is { } ally && targetKind == EntityKind.Player ? ally : ownEntityId),
            SkillTargetType.Self => new ActionBarAction(ActionBarActionKind.UseOnEntity, skill, ownEntityId),
            _ => new ActionBarAction(ActionBarActionKind.StartAreaAim, skill),
        };
    }

    /// <summary>Volta ao estado inicial: barra vazia, nada aprendido e sem recargas.</summary>
    public void Clear()
    {
        ClearSlots();
        _learned.Clear();
        _skillCooldowns.Clear();
        _itemCooldowns.Clear();
    }

    private static long Remaining(Dictionary<string, (long End, long Total)> table, string? id, long nowMs) =>
        id is not null && table.TryGetValue(id, out var cooldown) && cooldown.End > nowMs ? cooldown.End - nowMs : 0;

    private void ClearSlots()
    {
        for (var i = 0; i < _slots.Length; i++)
        {
            _slots[i] = ActionBarEntry.EmptyAt(i);
        }
    }

    private bool Set(int slot, ActionBarSlotKind kind, string? refId, bool autoUse)
    {
        if (!ActionBar.IsValidSlot(slot))
        {
            return false;
        }

        _slots[slot] = kind is ActionBarSlotKind.Skill or ActionBarSlotKind.Item && !string.IsNullOrEmpty(refId)
            ? new ActionBarEntry(slot, kind, refId, autoUse)
            : ActionBarEntry.EmptyAt(slot);
        return true;
    }
}
