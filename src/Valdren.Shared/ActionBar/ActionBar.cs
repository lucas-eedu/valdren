using Valdren.Shared.Data;

namespace Valdren.Shared.ActionBar;

/// <summary>Por que uma entrada salva da barra foi descartada na carga.</summary>
public enum ActionBarDiscardReason
{
    /// <summary>Espaço fora de 0 a 23.</summary>
    SlotOutOfRange,

    /// <summary>Tipo fora do enum ou vazio.</summary>
    InvalidKind,

    /// <summary>Skill que não existe nos dados.</summary>
    UnknownSkill,

    /// <summary>Skill de outra classe (ou de monstro).</summary>
    WrongClass,

    /// <summary>Skill que o personagem não aprendeu.</summary>
    NotLearned,

    /// <summary>Item que não existe nos dados.</summary>
    UnknownItem,

    /// <summary>Item que não é <c>consumivel</c>.</summary>
    NotConsumable,

    /// <summary>A mesma skill ou o mesmo item já estava num espaço menor.</summary>
    DuplicateRef,

    /// <summary>Outra entrada já ocupava o mesmo espaço.</summary>
    DuplicateSlot,
}

/// <summary>Uma entrada salva descartada na carga, com o motivo.</summary>
/// <param name="Entry">A entrada, como veio do banco.</param>
/// <param name="Reason">O motivo.</param>
public readonly record struct ActionBarDiscard(ActionBarEntry Entry, ActionBarDiscardReason Reason);

/// <summary>
/// Barra de ação de um personagem, pura e testável (ver
/// <c>docs/tecnico/barra-de-acao.md</c>): <see cref="SlotCount"/> espaços,
/// cada um vazio, com uma skill aprendida da classe ou com um consumível, e a
/// marca de uso automático. A mesma skill ou o mesmo item fica em um só
/// espaço. Cada operação devolve os espaços mudados. Espaços 0 a 5: fileira
/// de cima à esquerda; 6 a 11: de baixo à esquerda; 12 a 17: de cima à
/// direita; 18 a 23: de baixo à direita.
/// </summary>
public sealed class ActionBar
{
    /// <summary>PROVISÓRIO: quantidade de espaços (duas fileiras de 6 de cada lado).</summary>
    public const int SlotCount = 24;

    private readonly ActionBarEntry[] _slots = new ActionBarEntry[SlotCount];

    /// <summary>Cria a barra vazia.</summary>
    public ActionBar()
    {
        for (var i = 0; i < SlotCount; i++)
        {
            _slots[i] = ActionBarEntry.EmptyAt(i);
        }
    }

    /// <summary>Se o número é de um espaço da barra (0 a 23).</summary>
    public static bool IsValidSlot(int slot) => slot >= 0 && slot < SlotCount;

    /// <summary>Conteúdo do espaço; vazio para espaço fora da barra.</summary>
    public ActionBarEntry SlotAt(int slot) => IsValidSlot(slot) ? _slots[slot] : ActionBarEntry.EmptyAt(slot);

    /// <summary>
    /// Diz se o conteúdo pode ir para a barra do personagem: vazio sempre;
    /// skill existente, da classe e aprendida; item existente do tipo
    /// <c>consumivel</c> (ter o item não é exigido). Tipo fora do enum: não.
    /// </summary>
    /// <param name="data">Dados do jogo.</param>
    /// <param name="classId">Classe do personagem.</param>
    /// <param name="isLearned">Diz se o personagem aprendeu a skill.</param>
    /// <param name="kind">Tipo pedido.</param>
    /// <param name="refId">Id pedido.</param>
    public static bool IsAllowed(
        GameData data, string? classId, Func<string, bool> isLearned, ActionBarSlotKind kind, string? refId) =>
        Problem(data, classId, isLearned, kind, refId) is null;

    /// <summary>
    /// Troca o conteúdo do espaço, se for permitido (<see cref="IsAllowed"/>).
    /// <see cref="ActionBarSlotKind.Empty"/> esvazia (e tira o automático).
    /// A mesma skill ou o mesmo item em outro espaço sai de lá.
    /// </summary>
    /// <param name="slot">Espaço.</param>
    /// <param name="kind">Tipo.</param>
    /// <param name="refId">Id da skill ou do item.</param>
    /// <param name="autoUse">Marca de uso automático.</param>
    /// <param name="data">Dados do jogo.</param>
    /// <param name="classId">Classe do personagem.</param>
    /// <param name="isLearned">Diz se o personagem aprendeu a skill.</param>
    /// <param name="changed">Espaços mudados (o pedido primeiro); vazia na recusa.</param>
    /// <returns><c>false</c> com espaço fora da barra ou conteúdo recusado.</returns>
    public bool TrySet(
        int slot,
        ActionBarSlotKind kind,
        string? refId,
        bool autoUse,
        GameData data,
        string? classId,
        Func<string, bool> isLearned,
        out IReadOnlyList<int> changed)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(isLearned);
        changed = [];
        if (!IsValidSlot(slot) || !IsAllowed(data, classId, isLearned, kind, refId))
        {
            return false;
        }

        var result = new List<int> { slot };
        if (kind == ActionBarSlotKind.Empty)
        {
            _slots[slot] = ActionBarEntry.EmptyAt(slot);
        }
        else
        {
            var other = IndexOf(kind, refId!);
            if (other >= 0 && other != slot)
            {
                _slots[other] = ActionBarEntry.EmptyAt(other);
                result.Add(other);
            }

            _slots[slot] = new ActionBarEntry(slot, kind, refId!, autoUse);
        }

        changed = result;
        return true;
    }

    /// <summary>
    /// Troca o conteúdo de dois espaços (com a marca de automático). Espaço
    /// fora da barra ou os dois iguais: nada muda.
    /// </summary>
    /// <param name="from">Espaço de origem.</param>
    /// <param name="to">Espaço de destino.</param>
    /// <param name="changed">Os dois espaços, origem primeiro; vazia quando nada muda.</param>
    public bool TryMove(int from, int to, out IReadOnlyList<int> changed)
    {
        changed = [];
        if (!IsValidSlot(from) || !IsValidSlot(to) || from == to)
        {
            return false;
        }

        var a = _slots[from];
        var b = _slots[to];
        _slots[from] = b with { Slot = from };
        _slots[to] = a with { Slot = to };
        changed = [from, to];
        return true;
    }

    /// <summary>
    /// Põe o conteúdo no primeiro espaço vazio (0 a 23), sem automático. Se ele
    /// já está na barra ou a barra está cheia, nada muda.
    /// </summary>
    /// <param name="kind">Tipo (skill ou item).</param>
    /// <param name="refId">Id.</param>
    /// <param name="slot">Espaço usado; −1 quando nada muda.</param>
    public bool PlaceInFirstEmpty(ActionBarSlotKind kind, string refId, out int slot)
    {
        ArgumentNullException.ThrowIfNull(refId);
        slot = -1;
        if (kind == ActionBarSlotKind.Empty || IndexOf(kind, refId) >= 0)
        {
            return false;
        }

        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i].IsEmpty)
            {
                _slots[i] = new ActionBarEntry(i, kind, refId, false);
                slot = i;
                return true;
            }
        }

        return false;
    }

    /// <summary>Espaço com a mesma skill ou o mesmo item; −1 se não está na barra.</summary>
    public int IndexOf(ActionBarSlotKind kind, string refId)
    {
        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i].Kind == kind && string.Equals(_slots[i].RefId, refId, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Só os espaços ocupados, em ordem de espaço.</summary>
    public ActionBarEntry[] ToEntries() => _slots.Where(s => !s.IsEmpty).ToArray();

    /// <summary>
    /// Monta a barra com as entradas salvas, saneando: entra só o que
    /// <see cref="IsAllowed"/> aceita, num espaço válido, sem repetir espaço
    /// nem conteúdo (com referência repetida, fica a do menor espaço). Cada
    /// entrada fora vai para <paramref name="discarded"/>, com o motivo.
    /// </summary>
    /// <param name="entries">Entradas salvas, em qualquer ordem.</param>
    /// <param name="data">Dados do jogo.</param>
    /// <param name="classId">Classe do personagem.</param>
    /// <param name="isLearned">Diz se o personagem aprendeu a skill.</param>
    /// <param name="discarded">Entradas descartadas, na ordem de espaço.</param>
    public static ActionBar FromEntries(
        IEnumerable<ActionBarEntry> entries,
        GameData data,
        string? classId,
        Func<string, bool> isLearned,
        out IReadOnlyList<ActionBarDiscard> discarded)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(isLearned);

        var bar = new ActionBar();
        var dropped = new List<ActionBarDiscard>();
        var taken = new bool[SlotCount];

        // OrderBy é estável: no espaço repetido, fica a primeira entrada recebida.
        foreach (var entry in entries.Where(e => e is not null).OrderBy(e => e.Slot))
        {
            ActionBarDiscardReason? reason = !IsValidSlot(entry.Slot)
                ? ActionBarDiscardReason.SlotOutOfRange
                : taken[entry.Slot]
                    ? ActionBarDiscardReason.DuplicateSlot
                    : entry.Kind == ActionBarSlotKind.Empty
                        ? ActionBarDiscardReason.InvalidKind
                        : Problem(data, classId, isLearned, entry.Kind, entry.RefId);

            if (reason is null && bar.IndexOf(entry.Kind, entry.RefId) >= 0)
            {
                reason = ActionBarDiscardReason.DuplicateRef;
            }

            if (reason is { } why)
            {
                dropped.Add(new ActionBarDiscard(entry, why));
                continue;
            }

            taken[entry.Slot] = true;
            bar._slots[entry.Slot] = new ActionBarEntry(entry.Slot, entry.Kind, entry.RefId, entry.AutoUse);
        }

        discarded = dropped;
        return bar;
    }

    /// <summary>
    /// Barra padrão de quem não tem nenhuma linha salva: as skills aprendidas
    /// da classe em <see cref="GameData.InBarOrder"/> (a skill inicial da
    /// classe primeiro), a partir do espaço 0, até encher a barra.
    /// </summary>
    /// <param name="data">Dados do jogo.</param>
    /// <param name="classId">Classe do personagem.</param>
    /// <param name="learnedSkillIds">Skills aprendidas.</param>
    public static ActionBar DefaultFor(GameData data, string? classId, IEnumerable<string> learnedSkillIds)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(learnedSkillIds);
        var bar = new ActionBar();
        var slot = 0;
        foreach (var skill in data.InBarOrder(learnedSkillIds))
        {
            if (slot >= SlotCount)
            {
                break;
            }

            if (!string.Equals(skill.ClassId, classId, StringComparison.Ordinal))
            {
                continue;
            }

            bar._slots[slot] = new ActionBarEntry(slot, ActionBarSlotKind.Skill, skill.Id, false);
            slot++;
        }

        return bar;
    }

    private static ActionBarDiscardReason? Problem(
        GameData data, string? classId, Func<string, bool> isLearned, ActionBarSlotKind kind, string? refId)
    {
        switch (kind)
        {
            case ActionBarSlotKind.Empty:
                return null;
            case ActionBarSlotKind.Skill:
                if (!data.TryGetSkill(refId, out var skill))
                {
                    return ActionBarDiscardReason.UnknownSkill;
                }

                if (skill.ClassId is null || !string.Equals(skill.ClassId, classId, StringComparison.Ordinal))
                {
                    return ActionBarDiscardReason.WrongClass;
                }

                return isLearned(skill.Id) ? null : ActionBarDiscardReason.NotLearned;
            case ActionBarSlotKind.Item:
                if (!data.TryGetItem(refId, out var item))
                {
                    return ActionBarDiscardReason.UnknownItem;
                }

                return item.Type == ItemType.Consumable ? null : ActionBarDiscardReason.NotConsumable;
            default:
                return ActionBarDiscardReason.InvalidKind;
        }
    }
}
