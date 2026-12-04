using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>Motivo da recusa de usar um item (<c>ItemUseRejected</c>).</summary>
public enum ItemUseRejectReason : byte
{
    /// <summary>Motivo não especificado.</summary>
    Unknown = 0,

    /// <summary>Item inexistente ou que não é <c>consumivel</c>.</summary>
    NotUsable = 1,

    /// <summary>O personagem não tem o item no inventário.</summary>
    NotInInventory = 2,

    /// <summary>A recarga do item ainda não venceu.</summary>
    OnCooldown = 3,

    /// <summary>Nada a restaurar: vida ou mana (ou as duas, no item misto) já cheias.</summary>
    AlreadyFull = 4,
}

/// <summary>
/// Regra pura do uso de um consumível (ver <c>docs/tecnico/barra-de-acao.md</c>),
/// na ordem em que o servidor confere; a primeira regra que falha decide:
/// item inexistente ou que não é consumível, sem o item no inventário,
/// recarga correndo e nada a restaurar. Jogador morto ou fora do jogo é
/// conferido antes, por quem chama (o pedido é ignorado sem resposta).
/// </summary>
public static class ConsumableRules
{
    /// <summary>
    /// Confere o uso. Devolve <c>null</c> quando o uso é aceito, com os dados
    /// do consumível em <paramref name="consumable"/>.
    /// </summary>
    /// <param name="data">Dados do jogo.</param>
    /// <param name="itemId">Id pedido.</param>
    /// <param name="countInInventory">Quantidade do item no inventário.</param>
    /// <param name="cooldownEndsMs">Fim da recarga do item; <c>null</c> sem recarga.</param>
    /// <param name="nowMs">Agora, no mesmo relógio da recarga.</param>
    /// <param name="hp">Vida atual.</param>
    /// <param name="maxHp">Vida máxima.</param>
    /// <param name="mp">Mana atual.</param>
    /// <param name="maxMp">Mana máxima.</param>
    /// <param name="consumable">Dados do consumível, quando o item é consumível.</param>
    public static ItemUseRejectReason? Check(
        GameData data,
        string? itemId,
        int countInInventory,
        long? cooldownEndsMs,
        long nowMs,
        int hp,
        int maxHp,
        int mp,
        int maxMp,
        out ConsumableData? consumable)
    {
        ArgumentNullException.ThrowIfNull(data);
        consumable = null;
        if (!data.TryGetItem(itemId, out var item)
            || item.Type != ItemType.Consumable
            || item.Consumable is not { } found)
        {
            return ItemUseRejectReason.NotUsable;
        }

        consumable = found;
        if (countInInventory <= 0)
        {
            return ItemUseRejectReason.NotInInventory;
        }

        if (cooldownEndsMs is { } end && end > nowMs)
        {
            return ItemUseRejectReason.OnCooldown;
        }

        return NothingToRestore(found, hp, maxHp, mp, maxMp) ? ItemUseRejectReason.AlreadyFull : null;
    }

    /// <summary>
    /// Nada a restaurar: vida cheia num item só de vida, mana cheia num item
    /// só de mana, ou as duas cheias num item que restaura as duas.
    /// </summary>
    public static bool NothingToRestore(ConsumableData consumable, int hp, int maxHp, int mp, int maxMp)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        var hpFull = hp >= maxHp;
        var mpFull = mp >= maxMp;
        var restoresHp = consumable.RestoreHp > 0;
        var restoresMp = consumable.RestoreMp > 0;
        return (!restoresHp || hpFull) && (!restoresMp || mpFull);
    }

    /// <summary>Quanto o uso restaura de fato, sem passar do máximo (nunca negativo).</summary>
    /// <returns>A vida e a mana restauradas.</returns>
    public static (int Hp, int Mp) Restored(ConsumableData consumable, int hp, int maxHp, int mp, int maxMp)
    {
        ArgumentNullException.ThrowIfNull(consumable);
        return (
            Math.Max(0, Math.Min(consumable.RestoreHp, maxHp - hp)),
            Math.Max(0, Math.Min(consumable.RestoreMp, maxMp - mp)));
    }
}
