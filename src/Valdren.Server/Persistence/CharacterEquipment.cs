namespace Valdren.Server.Persistence;

/// <summary>
/// Um espaço ocupado do equipamento de um personagem (tabela
/// <c>CharacterEquipment</c>, chave <c>(CharacterId, Slot)</c>). Espaço vazio
/// não tem linha. Ver <c>docs/tecnico/equipamento.md</c>.
/// </summary>
public sealed class CharacterEquipment
{
    /// <summary>Personagem dono (chave estrangeira para <see cref="Character"/>, com exclusão em cascata).</summary>
    public long CharacterId { get; set; }

    /// <summary>Espaço de equipamento: o valor inteiro de <c>EquipmentSlot</c> (0 a 7).</summary>
    public int Slot { get; set; }

    /// <summary>Id do item (de <c>data/items.json</c>).</summary>
    public required string ItemId { get; set; }
}
