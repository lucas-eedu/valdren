using Valdren.Shared.Data;

namespace Valdren.Shared.Items;

/// <summary>Por que o personagem não pode usar um item.</summary>
public enum ItemUseBlock
{
    /// <summary>Pode usar.</summary>
    None,

    /// <summary>A classe do personagem não está nas classes permitidas do item.</summary>
    WrongClass,

    /// <summary>Nível do personagem abaixo do nível exigido pelo item.</summary>
    LevelTooLow,
}

/// <summary>
/// Se o personagem pode usar um item, para o destaque em vermelho e o aviso
/// da dica nas telas de itens. Mesma ordem de conferência do servidor
/// (<see cref="Equipment.TryEquip"/>): classe antes do nível. Só mostra; quem
/// decide é o servidor.
/// </summary>
public static class ItemUsability
{
    /// <summary>
    /// O motivo de não poder usar, ou <see cref="ItemUseBlock.None"/>. Item que
    /// não é equipamento (item de missão, consumível ou moeda) sempre pode: não é destacado. Classe
    /// vazia (ainda sem a classe do personagem) também pode, para não pintar
    /// tudo de vermelho sem informação.
    /// </summary>
    /// <param name="item">O item.</param>
    /// <param name="classId">Classe do personagem; <c>null</c> ou vazia quando ainda não é conhecida.</param>
    /// <param name="level">Nível do personagem.</param>
    public static ItemUseBlock Check(ItemData item, string? classId, int level)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Type != ItemType.Equipment || item.Equipment is not { } equipment || string.IsNullOrEmpty(classId))
        {
            return ItemUseBlock.None;
        }

        if (!equipment.AllowedClasses.Contains(classId, StringComparer.Ordinal))
        {
            return ItemUseBlock.WrongClass;
        }

        return level < equipment.RequiredLevel ? ItemUseBlock.LevelTooLow : ItemUseBlock.None;
    }

    /// <summary>Se o personagem pode usar o item (ver <see cref="Check"/>).</summary>
    public static bool CanUse(ItemData item, string? classId, int level) => Check(item, classId, level) == ItemUseBlock.None;
}
