namespace Valdren.Server.Persistence;

/// <summary>
/// Um espaço ocupado da barra de ação de um personagem (tabela
/// <c>CharacterActionBar</c>, chave <c>(CharacterId, Slot)</c>). Ver
/// <c>docs/tecnico/barra-de-acao.md</c>.
/// </summary>
public sealed class CharacterActionBarSlot
{
    /// <summary>Personagem dono (chave estrangeira para <see cref="Character"/>, com exclusão em cascata).</summary>
    public long CharacterId { get; set; }

    /// <summary>Espaço da barra (0 a 23).</summary>
    public int Slot { get; set; }

    /// <summary>Tipo do conteúdo (valor de <c>ActionBarSlotKind</c>: 1 skill, 2 item).</summary>
    public short Kind { get; set; }

    /// <summary>Id da skill ou do item.</summary>
    public required string RefId { get; set; }

    /// <summary>Marca de uso automático.</summary>
    public bool AutoUse { get; set; }
}
