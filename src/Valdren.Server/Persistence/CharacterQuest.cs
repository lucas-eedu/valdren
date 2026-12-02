namespace Valdren.Server.Persistence;

/// <summary>
/// Uma missão ativa de um personagem, com o progresso (tabela
/// <c>CharacterQuests</c>, chave <c>(CharacterId, QuestId)</c>). Ver
/// <c>docs/tecnico/missoes.md</c>.
/// </summary>
public sealed class CharacterQuest
{
    /// <summary>Personagem dono (chave estrangeira para <see cref="Character"/>, com exclusão em cascata).</summary>
    public long CharacterId { get; set; }

    /// <summary>Id da missão (de <c>data/quests.json</c>).</summary>
    public required string QuestId { get; set; }

    /// <summary>Valor de cada objetivo, na ordem de <c>objectives</c> (coluna <c>integer[]</c>).</summary>
    public required int[] Progress { get; set; }
}
