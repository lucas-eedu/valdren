using Valdren.Shared.Data;
using Valdren.Shared.Messages;

namespace Valdren.Shared.Items;

/// <summary>
/// Textos, em português, dos avisos do recolhimento automático do loot
/// (auto-loot) no chat do cliente. PROVISÓRIOS: ver
/// <c>docs/design/2026-12-04-valores-provisorios-auto-loot.md</c>. Item que o
/// cliente não conhece aparece pelo id.
/// </summary>
public static class LootTexts
{
    /// <summary>Resposta ao <c>/recolher</c> com o auto-loot ligado. PROVISÓRIO.</summary>
    public const string AutoLootOn = "Recolher automático ligado.";

    /// <summary>Resposta ao <c>/recolher</c> com o auto-loot desligado. PROVISÓRIO.</summary>
    public const string AutoLootOff = "Recolher automático desligado.";

    /// <summary>Linha do chat para o estado do auto-loot. PROVISÓRIO.</summary>
    public static string AutoLootState(bool enabled) => enabled ? AutoLootOn : AutoLootOff;

    /// <summary>
    /// Linha do chat para o loot entregue: "Recolhido: {item}." no inventário,
    /// "Inventário cheio: {item} caiu no chão." e "{item} caiu no chão." no
    /// chão; com quantidade maior que 1, o item vem com "×{n}". PROVISÓRIO.
    /// </summary>
    /// <param name="looted">Mensagem do servidor.</param>
    /// <param name="data">Dados do jogo, para o nome do item; sem eles (ou item desconhecido), o id.</param>
    public static string Looted(ItemLooted looted, GameData? data)
    {
        ArgumentNullException.ThrowIfNull(looted);

        var item = ItemLabel(looted.ItemId, looted.Quantity, data);
        return looted.Destination switch
        {
            LootDestination.GroundInventoryFull => $"Inventário cheio: {item} caiu no chão.",
            LootDestination.GroundAutoLootOff => $"{item} caiu no chão.",
            _ => $"Recolhido: {item}.",
        };
    }

    private static string ItemLabel(string? itemId, int quantity, GameData? data)
    {
        var name = data is not null && data.TryGetItem(itemId, out var item) ? item.Name : itemId ?? string.Empty;
        return quantity > 1 ? $"{name} ×{quantity}" : name;
    }
}
