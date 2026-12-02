namespace Valdren.Server.Persistence;

/// <summary>
/// Uma missão concluída (entregue) por um personagem (tabela
/// <c>CharacterCompletedQuests</c>, chave <c>(CharacterId, QuestId)</c>). Ver
/// <c>docs/tecnico/missoes.md</c>.
/// </summary>
public sealed class CharacterCompletedQuest
{
    /// <summary>Personagem dono (chave estrangeira para <see cref="Character"/>, com exclusão em cascata).</summary>
    public long CharacterId { get; set; }

    /// <summary>Id da missão (de <c>data/quests.json</c>).</summary>
    public required string QuestId { get; set; }
}
