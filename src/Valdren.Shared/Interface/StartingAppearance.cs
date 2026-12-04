using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Shared.Interface;

/// <summary>
/// Equipamento visível do personagem novo de uma classe, para o boneco da
/// tela de criação. Usa a mesma regra de "visível" da lista de personagens
/// (<see cref="VisibleEquipment.FromEntries"/>). Função pura, sem rede nem Godot.
/// </summary>
public static class StartingAppearance
{
    /// <summary>
    /// Os 8 ids na ordem de <see cref="EquipmentSlot"/>, com o set inicial da
    /// classe (<see cref="ClassData.StartingEquipment"/>). Item que não existe
    /// ou não é equipamento é ignorado; classe sem set dá 8 <c>""</c>.
    /// </summary>
    /// <param name="classData">Classe escolhida.</param>
    /// <param name="data">Dados do jogo.</param>
    public static string[] Slots(ClassData classData, GameData data)
    {
        ArgumentNullException.ThrowIfNull(classData);
        ArgumentNullException.ThrowIfNull(data);

        var entries = new List<EquipmentEntry>();
        foreach (var itemId in classData.StartingEquipment ?? [])
        {
            if (data.TryGetItem(itemId, out var item) && item.Equipment is { } equipment)
            {
                entries.Add(new EquipmentEntry(equipment.Slot, item.Id));
            }
        }

        return VisibleEquipment.FromEntries(entries, data);
    }
}
