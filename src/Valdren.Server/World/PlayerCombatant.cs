using Valdren.Shared.Appearance;
using Valdren.Shared.Combat;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Pvp;
using Valdren.Shared.Quests;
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
/// <param name="LearnedSkills">
/// Ids das skills aprendidas com o mestre da classe (conjunto, sem ordem);
/// nulo é nenhuma. Vai junto na troca de zona e no renascimento.
/// </param>
/// <param name="Quests">
/// Missões do personagem: a mesma instância do personagem em jogo (como o
/// <see cref="Vitals"/>); nula é sem missões (a zona ignora tudo de missão
/// para esse jogador). Vai junto na troca de zona e no renascimento.
/// </param>
/// <param name="Inventory">
/// Inventário do personagem, a mesma instância do personagem em jogo, para a
/// zona dar e tirar itens de missão; nulo é sem inventário.
/// </param>
/// <param name="Look">
/// Aparência escolhida na criação (gênero, pele, penteado e cor do cabelo);
/// nula é a padrão. Vai junto na troca de zona e no renascimento.
/// </param>
/// <param name="Loot">
/// Preferências de loot da sessão (auto-loot), a mesma instância do
/// personagem em jogo; nula é auto-loot ligado. Vai junto na troca de zona e
/// no renascimento.
/// </param>
/// <param name="Pvp">
/// Estado de PvP (karma e marcação), a mesma instância do personagem em
/// jogo; nulo é sem karma e sem marcação. Vai junto na troca de zona e no
/// renascimento (ver <c>docs/tecnico/pvp.md</c>).
/// </param>
/// <remarks>
/// A igualdade compara o conteúdo da aparência, com nulo igual a tudo vazio,
/// o conjunto das skills aprendidas, com nulo igual a vazio, as missões, o
/// inventário, as preferências de loot e o estado de PvP por referência e o
/// <see cref="Look"/>, com nulo igual ao padrão.
/// </remarks>
public sealed record PlayerCombatant(
    int Level,
    CharacterStats Stats,
    Vitals Vitals,
    AttackType BasicAttack,
    string? ClassId = null,
    IReadOnlyList<string>? Appearance = null,
    IReadOnlyCollection<string>? LearnedSkills = null,
    QuestLog? Quests = null,
    Inventory? Inventory = null,
    CharacterLook? Look = null,
    LootPreferences? Loot = null,
    PvpState? Pvp = null)
{
    /// <summary>A aparência escolhida na criação; nula vira a padrão (<see cref="CharacterLookDefaults.Look"/>).</summary>
    public CharacterLook LookOrDefault => Look ?? CharacterLookDefaults.Look;

    /// <summary>Igualdade pelo conteúdo, inclusive o da aparência e o das skills aprendidas.</summary>
    public bool Equals(PlayerCombatant? other) =>
        other is not null
        && Level == other.Level
        && Stats == other.Stats
        && ReferenceEquals(Vitals, other.Vitals)
        && BasicAttack == other.BasicAttack
        && string.Equals(ClassId, other.ClassId, StringComparison.Ordinal)
        && AppearanceOrEmpty(Appearance).SequenceEqual(AppearanceOrEmpty(other.Appearance), StringComparer.Ordinal)
        && SortedSkills(LearnedSkills).SequenceEqual(SortedSkills(other.LearnedSkills), StringComparer.Ordinal)
        && ReferenceEquals(Quests, other.Quests)
        && ReferenceEquals(Inventory, other.Inventory)
        && LookOrDefault == other.LookOrDefault
        && ReferenceEquals(Loot, other.Loot)
        && ReferenceEquals(Pvp, other.Pvp);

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

        foreach (var skillId in SortedSkills(LearnedSkills))
        {
            hash.Add(skillId, StringComparer.Ordinal);
        }

        hash.Add(Quests is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Quests));
        hash.Add(Inventory is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Inventory));
        hash.Add(LookOrDefault);
        hash.Add(Loot is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Loot));
        hash.Add(Pvp is null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Pvp));
        return hash.ToHashCode();
    }

    private static IEnumerable<string> AppearanceOrEmpty(IReadOnlyList<string>? appearance) =>
        appearance ?? Enumerable.Repeat(string.Empty, Valdren.Shared.Items.Equipment.SlotCount);

    /// <summary>As aprendidas sem repetição, em ordem ordinal; nulo vira vazio.</summary>
    private static IEnumerable<string> SortedSkills(IReadOnlyCollection<string>? skills) =>
        (skills ?? []).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
}
