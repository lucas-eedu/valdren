using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;
using Valdren.Shared.Quests;

namespace Valdren.Server.Characters;

/// <summary>
/// Cópia imutável do estado salvo de um personagem, tirada na thread do ciclo
/// e gravada fora dela pelo <see cref="CharacterSaver"/> (decisão 7 do plano
/// técnico), inclusive o inventário inteiro, o equipamento, as skills aprendidas e as missões.
/// </summary>
/// <param name="CharacterId">Id do personagem no banco.</param>
/// <param name="ZoneId">Zona em que o personagem estava.</param>
/// <param name="X">Coluna do tile.</param>
/// <param name="Y">Fileira do tile.</param>
/// <param name="Level">Nível.</param>
/// <param name="Experience">Experiência.</param>
/// <param name="CurrentHp">Vida atual.</param>
/// <param name="CurrentMp">Mana atual.</param>
/// <param name="TakenAt">Momento em que a cópia foi tirada, em UTC.</param>
/// <param name="Inventory">
/// Espaços ocupados do inventário, em ordem de espaço: um array montado no
/// ciclo (<see cref="Valdren.Shared.Items.Inventory.ToEntries"/>), nunca a lista viva do inventário.
/// </param>
/// <param name="Equipment">
/// Espaços ocupados do equipamento, na ordem de espaço: um array montado no
/// ciclo (<see cref="Valdren.Shared.Items.Equipment.ToEntries"/>).
/// </param>
/// <param name="LearnedSkills">
/// Ids das skills aprendidas com o mestre, em ordem ordinal: um array montado
/// no ciclo; nulo é nenhuma (a gravação troca as linhas por nenhuma).
/// </param>
/// <param name="ActiveQuests">
/// Missões ativas com o progresso, em ordem ordinal de id: cópias montadas no
/// ciclo (<see cref="QuestLog.ActiveEntries"/>); nulo é nenhuma.
/// </param>
/// <param name="CompletedQuests">Ids das missões concluídas, em ordem ordinal; nulo é nenhuma.</param>
/// <param name="ActionBar">
/// Espaços ocupados da barra de ação, em ordem de espaço: um array montado no
/// ciclo (<see cref="Valdren.Shared.ActionBar.ActionBar.ToEntries"/>); nulo é
/// nenhum (a gravação troca as linhas por nenhuma).
/// </param>
/// <param name="Karma">Karma do personagem (0 é sem karma; ver <c>docs/tecnico/pvp.md</c>).</param>
public sealed record CharacterSnapshot(
    long CharacterId,
    string ZoneId,
    int X,
    int Y,
    int Level,
    long Experience,
    int CurrentHp,
    int CurrentMp,
    DateTimeOffset TakenAt,
    IReadOnlyList<InventoryEntry> Inventory,
    IReadOnlyList<EquipmentEntry> Equipment,
    IReadOnlyList<string>? LearnedSkills = null,
    IReadOnlyList<QuestProgressEntry>? ActiveQuests = null,
    IReadOnlyList<string>? CompletedQuests = null,
    IReadOnlyList<ActionBarEntry>? ActionBar = null,
    int Karma = 0)
{
    /// <summary>A barra de ação; vazia quando <see cref="ActionBar"/> é nulo.</summary>
    public IReadOnlyList<ActionBarEntry> ActionBarOrEmpty => ActionBar ?? [];

    /// <summary>As skills aprendidas; vazio quando <see cref="LearnedSkills"/> é nulo.</summary>
    public IReadOnlyList<string> LearnedSkillsOrEmpty => LearnedSkills ?? [];

    /// <summary>As missões ativas; vazio quando <see cref="ActiveQuests"/> é nulo.</summary>
    public IReadOnlyList<QuestProgressEntry> ActiveQuestsOrEmpty => ActiveQuests ?? [];

    /// <summary>As missões concluídas; vazio quando <see cref="CompletedQuests"/> é nulo.</summary>
    public IReadOnlyList<string> CompletedQuestsOrEmpty => CompletedQuests ?? [];

    /// <summary>
    /// Igualdade pelo conteúdo, inclusive o das entradas do inventário, do
    /// equipamento, das skills e das missões (em ordem).
    /// </summary>
    public bool Equals(CharacterSnapshot? other) =>
        other is not null
        && CharacterId == other.CharacterId
        && string.Equals(ZoneId, other.ZoneId, StringComparison.Ordinal)
        && X == other.X
        && Y == other.Y
        && Level == other.Level
        && Experience == other.Experience
        && CurrentHp == other.CurrentHp
        && CurrentMp == other.CurrentMp
        && TakenAt == other.TakenAt
        && Inventory.SequenceEqual(other.Inventory)
        && Equipment.SequenceEqual(other.Equipment)
        && LearnedSkillsOrEmpty.SequenceEqual(other.LearnedSkillsOrEmpty, StringComparer.Ordinal)
        && ActiveQuestsOrEmpty.SequenceEqual(other.ActiveQuestsOrEmpty)
        && CompletedQuestsOrEmpty.SequenceEqual(other.CompletedQuestsOrEmpty, StringComparer.Ordinal)
        && ActionBarOrEmpty.SequenceEqual(other.ActionBarOrEmpty)
        && Karma == other.Karma;

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(CharacterId);
        hash.Add(ZoneId, StringComparer.Ordinal);
        hash.Add(X);
        hash.Add(Y);
        hash.Add(Level);
        hash.Add(Experience);
        hash.Add(CurrentHp);
        hash.Add(CurrentMp);
        hash.Add(TakenAt);
        foreach (var entry in Inventory)
        {
            hash.Add(entry);
        }

        foreach (var entry in Equipment)
        {
            hash.Add(entry);
        }

        foreach (var skillId in LearnedSkillsOrEmpty)
        {
            hash.Add(skillId, StringComparer.Ordinal);
        }

        foreach (var quest in ActiveQuestsOrEmpty)
        {
            hash.Add(quest);
        }

        foreach (var questId in CompletedQuestsOrEmpty)
        {
            hash.Add(questId, StringComparer.Ordinal);
        }

        foreach (var entry in ActionBarOrEmpty)
        {
            hash.Add(entry);
        }

        hash.Add(Karma);
        return hash.ToHashCode();
    }

    private bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append("CharacterId = ").Append(CharacterId)
            .Append(", ZoneId = ").Append(ZoneId)
            .Append(", X = ").Append(X)
            .Append(", Y = ").Append(Y)
            .Append(", Level = ").Append(Level)
            .Append(", Experience = ").Append(Experience)
            .Append(", CurrentHp = ").Append(CurrentHp)
            .Append(", CurrentMp = ").Append(CurrentMp)
            .Append(", TakenAt = ").Append(TakenAt)
            .Append(", Inventory = [").AppendJoin(", ", Inventory).Append(']')
            .Append(", Equipment = [").AppendJoin(", ", Equipment).Append(']')
            .Append(", LearnedSkills = [").AppendJoin(", ", LearnedSkillsOrEmpty).Append(']')
            .Append(", ActiveQuests = [").AppendJoin(", ", ActiveQuestsOrEmpty).Append(']')
            .Append(", CompletedQuests = [").AppendJoin(", ", CompletedQuestsOrEmpty).Append(']')
            .Append(", ActionBar = [").AppendJoin(", ", ActionBarOrEmpty).Append(']')
            .Append(", Karma = ").Append(Karma);
        return true;
    }
}

/// <summary>
/// Quem recebe as cópias tiradas no ciclo. <see cref="Submit"/> nunca espera
/// o banco: só entrega a cópia para ser gravada fora do ciclo.
/// </summary>
public interface ICharacterSnapshotSink
{
    /// <summary>Entrega a cópia para gravação e retorna na hora.</summary>
    void Submit(CharacterSnapshot snapshot);

    /// <summary>
    /// Gravação conjunta (troca entre jogadores): entrega duas ou mais cópias
    /// de personagens diferentes para serem gravadas juntas, numa única
    /// transação, e retorna na hora. Nenhuma cópia individual entregue depois
    /// passa à frente do grupo.
    /// </summary>
    /// <param name="snapshots">Cópias, uma por personagem (pelo menos duas).</param>
    void SubmitTogether(IReadOnlyList<CharacterSnapshot> snapshots);
}
