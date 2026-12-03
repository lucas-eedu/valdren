using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>
/// Equipamento visível no boneco de um personagem, para o resumo da lista de
/// personagens (<c>CharacterSummary.VisibleEquipment</c>). Função pura, sem
/// rede nem banco.
/// </summary>
public static class VisibleEquipment
{
    /// <summary>
    /// Os <see cref="Equipment.SlotCount"/> ids na ordem de
    /// <see cref="EquipmentSlot"/>. O id entra só se o item existe em
    /// <c>data/items.json</c>, é do tipo equipamento e tem <c>visual</c>; senão
    /// o espaço fica <c>""</c>. Entrada nula ou com espaço fora de 0 a 7 é
    /// ignorada. Nunca lança por equipamento salvo inválido: quem recusa o
    /// equipamento inválido é a entrada no mundo, não a listagem.
    /// PROVISÓRIO: o que conta como visível é o que o <c>CharacterLayers</c>
    /// desenha no boneco (ver <c>docs/tecnico/personagens.md</c>).
    /// </summary>
    /// <param name="entries">Entradas salvas do equipamento do personagem.</param>
    /// <param name="gameData">Dados do jogo.</param>
    public static string[] FromEntries(IEnumerable<EquipmentEntry> entries, GameData gameData)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(gameData);

        var slots = Equipment.EmptyAppearance();
        foreach (var entry in entries)
        {
            if (entry is null || !Equipment.IsValidSlot(entry.Slot))
            {
                continue;
            }

            if (gameData.TryGetItem(entry.ItemId, out var item)
                && item.Type == ItemType.Equipment
                && item.Equipment is { Visual: not null })
            {
                slots[(int)entry.Slot] = item.Id;
            }
        }

        return slots;
    }
}
