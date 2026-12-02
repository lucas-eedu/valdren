namespace Valdren.Server.Persistence;

/// <summary>
/// Um espaço ocupado do inventário de um personagem (tabela
/// <c>CharacterItems</c>, chave <c>(CharacterId, Slot)</c>). Espaço vazio não
/// tem linha. Ver <c>docs/tecnico/inventario.md</c>.
/// </summary>
public sealed class CharacterItem
{
    /// <summary>Personagem dono (chave estrangeira para <see cref="Character"/>, com exclusão em cascata).</summary>
    public long CharacterId { get; set; }

    /// <summary>Espaço do inventário (0 a 29).</summary>
    public int Slot { get; set; }

    /// <summary>Id do item (de <c>data/items.json</c>).</summary>
    public required string ItemId { get; set; }

    /// <summary>Quantidade (1 até a pilha máxima do item).</summary>
    public int Quantity { get; set; }
}
