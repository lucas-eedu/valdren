using Valdren.Shared.Combat;
using Valdren.Shared.Stats;

namespace Valdren.Shared.Data;

/// <summary>
/// Classe jogável, lida de <c>data/classes.json</c>. Os textos vêm da tabela de
/// classes **decidida** em <c>docs/design/2026-11-30-base-do-jogo.md</c>; os
/// atributos são provisórios (ver
/// <c>docs/design/2026-12-02-valores-provisorios-atributos.md</c>).
/// </summary>
/// <remarks>
/// A igualdade compara o conteúdo de <see cref="StartingEquipment"/> (em
/// ordem), não a referência da lista: duas classes lidas do mesmo JSON são iguais.
/// </remarks>
/// <param name="Id">Id fixo, gravado no personagem (por exemplo <c>dk</c>).</param>
/// <param name="Name">Nome de exibição.</param>
/// <param name="Role">Papel no grupo.</param>
/// <param name="Weapon">Arma da classe.</param>
/// <param name="Level1">Atributos no nível 1.</param>
/// <param name="PerLevel">Ganho de cada atributo a cada nível acima do 1.</param>
/// <param name="BasicAttack">
/// Tipo do ataque básico (campo <c>basicAttack</c>: <c>fisico</c> ou
/// <c>magico</c>); provisório. Padrão físico, para quem monta a classe à mão.
/// </param>
/// <param name="StartingEquipment">
/// Ids dos itens que o personagem novo já nasce vestindo (campo
/// <c>startingEquipment</c>, provisório); nulo é nenhum. Cada item vai no
/// espaço do próprio <c>slot</c>.
/// </param>
/// <param name="Description">
/// Texto curto da classe na tela de criação (campo <c>description</c>,
/// opcional e provisório); nulo é sem texto.
/// </param>
/// <param name="StartingSkill">
/// Id da skill inicial da classe (campo <c>startingSkill</c>, opcional e
/// provisório): o personagem novo já nasce com ela aprendida e no espaço 1 da
/// barra. Nulo é nenhuma.
/// </param>
public sealed record ClassData(
    string Id,
    string Name,
    string Role,
    string Weapon,
    CharacterStats Level1,
    CharacterStats PerLevel,
    AttackType BasicAttack = AttackType.Physical,
    IReadOnlyList<string>? StartingEquipment = null,
    string? Description = null,
    string? StartingSkill = null)
{
    /// <summary>Igualdade pelo conteúdo, inclusive o da lista do equipamento inicial.</summary>
    public bool Equals(ClassData? other) =>
        other is not null
        && string.Equals(Id, other.Id, StringComparison.Ordinal)
        && string.Equals(Name, other.Name, StringComparison.Ordinal)
        && string.Equals(Role, other.Role, StringComparison.Ordinal)
        && string.Equals(Weapon, other.Weapon, StringComparison.Ordinal)
        && Level1 == other.Level1
        && PerLevel == other.PerLevel
        && BasicAttack == other.BasicAttack
        && string.Equals(Description, other.Description, StringComparison.Ordinal)
        && string.Equals(StartingSkill, other.StartingSkill, StringComparison.Ordinal)
        && (StartingEquipment ?? []).SequenceEqual(other.StartingEquipment ?? [], StringComparer.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Id, StringComparer.Ordinal);
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(Role, StringComparer.Ordinal);
        hash.Add(Weapon, StringComparer.Ordinal);
        hash.Add(Level1);
        hash.Add(PerLevel);
        hash.Add(BasicAttack);
        hash.Add(Description, StringComparer.Ordinal);
        hash.Add(StartingSkill, StringComparer.Ordinal);
        foreach (var itemId in StartingEquipment ?? [])
        {
            hash.Add(itemId, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }
}
