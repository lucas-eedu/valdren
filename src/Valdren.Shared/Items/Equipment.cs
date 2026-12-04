using System.Diagnostics.CodeAnalysis;
using Valdren.Shared.Data;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Items;

/// <summary>Resultado de equipar ou desequipar.</summary>
public sealed class EquipmentChange
{
    private EquipmentChange(
        bool success,
        EquipmentRejectReason reason,
        IReadOnlyList<int> changedInventorySlots,
        IReadOnlyList<EquipmentSlot> changedEquipmentSlots)
    {
        Success = success;
        Reason = reason;
        ChangedInventorySlots = changedInventorySlots;
        ChangedEquipmentSlots = changedEquipmentSlots;
    }

    /// <summary>Se a operação deu certo.</summary>
    public bool Success { get; }

    /// <summary>Motivo da recusa; <see cref="EquipmentRejectReason.None"/> no sucesso.</summary>
    public EquipmentRejectReason Reason { get; }

    /// <summary>Espaços do inventário cujo conteúdo mudou, em ordem crescente; vazia na recusa.</summary>
    public IReadOnlyList<int> ChangedInventorySlots { get; }

    /// <summary>Espaços de equipamento cujo conteúdo mudou, na ordem do enum; vazia na recusa.</summary>
    public IReadOnlyList<EquipmentSlot> ChangedEquipmentSlots { get; }

    internal static EquipmentChange Accepted(IEnumerable<int> inventorySlots, IEnumerable<EquipmentSlot> equipmentSlots) =>
        new(
            true,
            EquipmentRejectReason.None,
            inventorySlots.Distinct().Order().ToArray(),
            equipmentSlots.Distinct().Order().ToArray());

    internal static EquipmentChange Rejected(EquipmentRejectReason reason) => new(false, reason, [], []);
}

/// <summary>
/// Equipamento de um personagem (ver <c>docs/tecnico/equipamento.md</c>):
/// os <see cref="SlotCount"/> espaços de <see cref="EquipmentSlot"/>, cada um
/// vazio ou com um item de equipamento daquele espaço. Classe pura, sem rede
/// nem banco; no servidor, uso exclusivo da thread do ciclo. Toda operação
/// recusada deixa o equipamento e o inventário exatamente como estavam.
/// </summary>
public sealed class Equipment
{
    /// <summary>Quantidade de espaços (os 8 do design da base).</summary>
    public const int SlotCount = 8;

    private readonly GameData _gameData;
    private readonly string?[] _slots = new string?[SlotCount];

    /// <summary>Cria um equipamento vazio.</summary>
    /// <param name="gameData">Dados do jogo: os itens e os bônus.</param>
    public Equipment(GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(gameData);
        _gameData = gameData;
    }

    /// <summary>Id do item no espaço; <c>null</c> no espaço vazio.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Espaço que não existe no enum.</exception>
    public string? this[EquipmentSlot slot]
    {
        get
        {
            if (!IsValidSlot(slot))
            {
                throw new ArgumentOutOfRangeException(nameof(slot), slot, "Espaço de equipamento inexistente.");
            }

            return _slots[(int)slot];
        }
    }

    /// <summary>Diz se o valor é um dos espaços de <see cref="EquipmentSlot"/>.</summary>
    public static bool IsValidSlot(EquipmentSlot slot) => (int)slot is >= 0 and < SlotCount;

    /// <summary>
    /// Equipa o item do espaço do inventário no espaço de equipamento pedido.
    /// O item que estava no espaço volta para o mesmo espaço do inventário de
    /// onde saiu o novo. Arma de duas mãos com a mão secundária ocupada manda
    /// a secundária para o inventário: para o espaço que vagou, se a principal
    /// estava vazia; senão para o primeiro espaço vazio. Sem lugar, recusa.
    /// </summary>
    /// <param name="inventory">Inventário do mesmo personagem.</param>
    /// <param name="inventorySlot">Espaço do inventário com o item.</param>
    /// <param name="slot">Espaço de equipamento pedido.</param>
    /// <param name="classId">Classe do personagem.</param>
    /// <param name="level">Nível do personagem.</param>
    public EquipmentChange TryEquip(Inventory inventory, int inventorySlot, EquipmentSlot slot, string classId, int level)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        if (!Inventory.IsValidSlot(inventorySlot) || !IsValidSlot(slot))
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.InvalidSlot);
        }

        var source = inventory[inventorySlot];
        if (source.IsEmpty)
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.EmptySource);
        }

        if (!_gameData.TryGetItem(source.ItemId, out var item)
            || item.Type != ItemType.Equipment
            || item.Equipment is not { } equipment
            || source.Quantity != 1)
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.NotEquipment);
        }

        if (equipment.Slot != slot)
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.WrongSlot);
        }

        if (!equipment.AllowedClasses.Contains(classId, StringComparer.Ordinal))
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.WrongClass);
        }

        if (level < equipment.RequiredLevel)
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.LevelTooLow);
        }

        if (slot == EquipmentSlot.OffHand && IsTwoHanded(_slots[(int)EquipmentSlot.MainHand]))
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.OffHandBlocked);
        }

        var previous = _slots[(int)slot];
        var offHand = _slots[(int)EquipmentSlot.OffHand];
        var expelOffHand = equipment.TwoHanded && offHand is not null;
        var offHandTarget = -1;
        if (expelOffHand)
        {
            offHandTarget = previous is null ? inventorySlot : inventory.FirstEmptySlot(except: inventorySlot);
            if (offHandTarget < 0)
            {
                return EquipmentChange.Rejected(EquipmentRejectReason.InventoryFull);
            }
        }

        // Tudo conferido: daqui em diante nada recusa.
        inventory.SetSlot(inventorySlot, previous is null ? InventorySlot.Empty : new InventorySlot(previous, 1));
        _slots[(int)slot] = item.Id;
        var inventorySlots = new List<int> { inventorySlot };
        var equipmentSlots = new List<EquipmentSlot> { slot };
        if (expelOffHand)
        {
            inventory.SetSlot(offHandTarget, new InventorySlot(offHand, 1));
            _slots[(int)EquipmentSlot.OffHand] = null;
            inventorySlots.Add(offHandTarget);
            equipmentSlots.Add(EquipmentSlot.OffHand);
        }

        return EquipmentChange.Accepted(inventorySlots, equipmentSlots);
    }

    /// <summary>
    /// Tira o item do espaço e o põe no inventário com
    /// <see cref="Inventory.TryAdd"/> (equipamento não empilha: ocupa o
    /// primeiro espaço vazio). Inventário cheio: recusa sem mudar nada.
    /// </summary>
    /// <param name="inventory">Inventário do mesmo personagem.</param>
    /// <param name="slot">Espaço de equipamento.</param>
    public EquipmentChange TryUnequip(Inventory inventory, EquipmentSlot slot)
    {
        ArgumentNullException.ThrowIfNull(inventory);

        if (!IsValidSlot(slot))
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.InvalidSlot);
        }

        var itemId = _slots[(int)slot];
        if (itemId is null)
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.EmptySource);
        }

        var added = inventory.TryAdd(itemId, 1);
        if (!added.Success)
        {
            return EquipmentChange.Rejected(EquipmentRejectReason.InventoryFull);
        }

        _slots[(int)slot] = null;
        return EquipmentChange.Accepted(added.ChangedSlots, [slot]);
    }

    /// <summary>
    /// Tira o item do espaço sem devolvê-lo ao inventário (a queda do item
    /// equipado na morte com karma, ver <c>docs/tecnico/pvp.md</c>). Espaço
    /// inexistente ou vazio: nada muda.
    /// </summary>
    /// <param name="slot">Espaço de equipamento.</param>
    /// <param name="itemId">Id do item tirado, no sucesso.</param>
    /// <returns><c>false</c> se o espaço não existe ou está vazio.</returns>
    public bool TryTake(EquipmentSlot slot, [NotNullWhen(true)] out string? itemId)
    {
        if (!IsValidSlot(slot) || _slots[(int)slot] is not { } found)
        {
            itemId = null;
            return false;
        }

        _slots[(int)slot] = null;
        itemId = found;
        return true;
    }

    /// <summary>
    /// Soma dos bônus dos itens equipados, como modificador para o
    /// <see cref="StatCalculator.Compute"/>: só os 6 atributos de
    /// <see cref="ItemBonuses"/>; intervalo, alcance e regenerações em 0.
    /// </summary>
    public CharacterStats TotalBonuses()
    {
        var total = CharacterStats.Zero;
        foreach (var itemId in _slots)
        {
            if (_gameData.TryGetItem(itemId, out var item) && item.Equipment is { } equipment)
            {
                var b = equipment.Bonuses;
                total += CharacterStats.Zero with
                {
                    MaxHp = b.MaxHp,
                    MaxMp = b.MaxMp,
                    PhysicalAttack = b.PhysicalAttack,
                    MagicAttack = b.MagicAttack,
                    PhysicalDefense = b.PhysicalDefense,
                    MagicDefense = b.MagicDefense,
                };
            }
        }

        return total;
    }

    /// <summary>
    /// Aparência: o id do item de cada espaço, na ordem de
    /// <see cref="EquipmentSlot"/>, com <c>""</c> no espaço vazio.
    /// </summary>
    public string[] AppearanceIds() => _slots.Select(id => id ?? string.Empty).ToArray();

    /// <summary>Aparência de um equipamento vazio (8 <c>""</c>).</summary>
    public static string[] EmptyAppearance() => Enumerable.Repeat(string.Empty, SlotCount).ToArray();

    /// <summary>Só os espaços ocupados, na ordem do enum.</summary>
    public EquipmentEntry[] ToEntries()
    {
        var entries = new List<EquipmentEntry>();
        for (var i = 0; i < SlotCount; i++)
        {
            if (_slots[i] is { } itemId)
            {
                entries.Add(new EquipmentEntry((EquipmentSlot)i, itemId));
            }
        }

        return entries.ToArray();
    }

    /// <summary>
    /// Monta o equipamento a partir das entradas salvas, conferindo cada uma
    /// contra os dados do jogo. Não reconfere classe nem nível (ver
    /// <c>docs/design/2026-12-02-valores-provisorios-equipamento.md</c>).
    /// Nunca descarta entrada inválida: recusa o conjunto inteiro com o
    /// primeiro problema.
    /// </summary>
    /// <param name="entries">Entradas salvas.</param>
    /// <param name="gameData">Dados do jogo.</param>
    /// <param name="equipment">O equipamento montado, no sucesso.</param>
    /// <param name="problem">O problema encontrado, na recusa.</param>
    /// <returns>
    /// <c>false</c> para espaço inexistente ou repetido, item inexistente, item
    /// que não é equipamento, item de outro espaço ou mão secundária ocupada
    /// com arma de duas mãos na principal.
    /// </returns>
    public static bool TryFromEntries(
        IEnumerable<EquipmentEntry> entries,
        GameData gameData,
        [NotNullWhen(true)] out Equipment? equipment,
        [NotNullWhen(false)] out string? problem)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(gameData);

        var result = new Equipment(gameData);
        foreach (var entry in entries)
        {
            if (entry is null)
            {
                equipment = null;
                problem = "entrada nula";
                return false;
            }

            if (!IsValidSlot(entry.Slot))
            {
                equipment = null;
                problem = $"espaço {(int)entry.Slot} fora do intervalo 0 a {SlotCount - 1}";
                return false;
            }

            var slotName = SlotName(entry.Slot);
            if (result._slots[(int)entry.Slot] is not null)
            {
                equipment = null;
                problem = $"espaço {slotName} repetido";
                return false;
            }

            if (!gameData.TryGetItem(entry.ItemId, out var item))
            {
                equipment = null;
                problem = $"item '{entry.ItemId}' no espaço {slotName} não existe em items.json";
                return false;
            }

            if (item.Type != ItemType.Equipment || item.Equipment is null)
            {
                equipment = null;
                problem = $"item '{item.Id}' no espaço {slotName} não é equipamento";
                return false;
            }

            if (item.Equipment.Slot != entry.Slot)
            {
                equipment = null;
                problem = $"item '{item.Id}' no espaço {slotName} é do espaço {SlotName(item.Equipment.Slot)}";
                return false;
            }

            result._slots[(int)entry.Slot] = item.Id;
        }

        var mainHand = result._slots[(int)EquipmentSlot.MainHand];
        var offHand = result._slots[(int)EquipmentSlot.OffHand];
        if (offHand is not null && result.IsTwoHanded(mainHand))
        {
            equipment = null;
            problem = $"item '{offHand}' no espaço {SlotName(EquipmentSlot.OffHand)} com a arma de duas mãos '{mainHand}' no espaço {SlotName(EquipmentSlot.MainHand)}";
            return false;
        }

        equipment = result;
        problem = null;
        return true;
    }

    private bool IsTwoHanded(string? itemId) =>
        _gameData.TryGetItem(itemId, out var item) && item.Equipment is { TwoHanded: true };

    private static string SlotName(EquipmentSlot slot) => GameDataLoader.EquipmentSlotNames[(int)slot];
}
