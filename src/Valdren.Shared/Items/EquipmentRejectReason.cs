namespace Valdren.Shared.Items;

/// <summary>
/// Motivo da recusa de equipar ou desequipar (ver
/// <c>docs/tecnico/equipamento.md</c>); vai para o cliente no
/// <c>EquipmentRejected</c>. Os valores são fixos: não mudam nem são reaproveitados.
/// </summary>
public enum EquipmentRejectReason : byte
{
    /// <summary>Sem recusa (a operação deu certo).</summary>
    None = 0,

    /// <summary>Espaço do inventário fora do intervalo ou espaço de equipamento que não existe.</summary>
    InvalidSlot = 1,

    /// <summary>Espaço de origem vazio (do inventário, ao equipar; do equipamento, ao desequipar).</summary>
    EmptySource = 2,

    /// <summary>O item não é do tipo <c>equipamento</c>.</summary>
    NotEquipment = 3,

    /// <summary>O espaço pedido não é o <c>slot</c> do item.</summary>
    WrongSlot = 4,

    /// <summary>A classe do personagem não está nas classes permitidas do item.</summary>
    WrongClass = 5,

    /// <summary>Nível do personagem abaixo do nível exigido pelo item.</summary>
    LevelTooLow = 6,

    /// <summary>Mão secundária com arma de duas mãos na principal.</summary>
    OffHandBlocked = 7,

    /// <summary>Sem espaço vazio no inventário para o item que sai do equipamento.</summary>
    InventoryFull = 8,

    /// <summary>Jogador morto não equipa nem desequipa.</summary>
    Dead = 9,
}
