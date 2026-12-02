namespace Valdren.Server.Persistence;

/// <summary>
/// Uma skill aprendida por um personagem com o mestre da classe (tabela
/// <c>CharacterSkills</c>, chave <c>(CharacterId, SkillId)</c>). Ver
/// <c>docs/tecnico/mestres-e-barra-de-skills.md</c>.
/// </summary>
public sealed class CharacterSkill
{
    /// <summary>Personagem dono (chave estrangeira para <see cref="Character"/>, com exclusão em cascata).</summary>
    public long CharacterId { get; set; }

    /// <summary>Id da skill (de <c>data/skills.json</c>).</summary>
    public required string SkillId { get; set; }
}
