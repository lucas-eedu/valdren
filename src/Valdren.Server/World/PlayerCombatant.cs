using Valdren.Shared.Combat;
using Valdren.Shared.Stats;

namespace Valdren.Server.World;

/// <summary>
/// Dados de combate de um jogador entregues à zona na entrada: nível,
/// atributos base, vida e mana, o tipo do ataque básico, a classe e a aparência.
/// </summary>
/// <remarks>
/// O <see cref="Vitals"/> é a mesma instância do personagem em jogo, para a
/// zona e o personagem verem a mesma vida. Sem perfil, o jogador entra com
/// nível 1, pode ser escolhido como alvo e não ataca. Os atributos efetivos
/// (base mais os efeitos de skill ativos) são calculados pela zona.
/// </remarks>
/// <param name="Level">Nível do personagem.</param>
/// <param name="Stats">Atributos <b>base</b> (classe, nível e equipamento), sem os efeitos de skill.</param>
/// <param name="Vitals">Vida e mana atuais (compartilhadas com o personagem em jogo).</param>
/// <param name="BasicAttack">Tipo do ataque básico da classe.</param>
/// <param name="ClassId">Id da classe; sem classe, o jogador não conhece nenhuma skill.</param>
/// <param name="Appearance">
/// Aparência: os 8 ids de item do equipamento, na ordem de
/// <c>EquipmentSlot</c>, com <c>""</c> no vazio; nulo é tudo vazio.
/// </param>
/// <remarks>
/// A igualdade compara o conteúdo da aparência, com nulo igual a tudo vazio.
/// </remarks>
public sealed record PlayerCombatant(
    int Level,
    CharacterStats Stats,
    Vitals Vitals,
    AttackType BasicAttack,
    string? ClassId = null,
    IReadOnlyList<string>? Appearance = null)
{
    /// <summary>Igualdade pelo conteúdo, inclusive o da aparência.</summary>
    public bool Equals(PlayerCombatant? other) =>
        other is not null
        && Level == other.Level
        && Stats == other.Stats
        && ReferenceEquals(Vitals, other.Vitals)
        && BasicAttack == other.BasicAttack
        && string.Equals(ClassId, other.ClassId, StringComparison.Ordinal)
        && AppearanceOrEmpty(Appearance).SequenceEqual(AppearanceOrEmpty(other.Appearance), StringComparer.Ordinal);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Level);
        hash.Add(Stats);
        hash.Add(Vitals);
        hash.Add(BasicAttack);
        hash.Add(ClassId, StringComparer.Ordinal);
        foreach (var itemId in AppearanceOrEmpty(Appearance))
        {
            hash.Add(itemId, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    private static IEnumerable<string> AppearanceOrEmpty(IReadOnlyList<string>? appearance) =>
        appearance ?? Enumerable.Repeat(string.Empty, Valdren.Shared.Items.Equipment.SlotCount);
}
