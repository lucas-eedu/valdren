using Valdren.Shared.Items;

namespace Valdren.Server.Characters;

/// <summary>
/// Cópia imutável do estado salvo de um personagem, tirada na thread do ciclo
/// e gravada fora dela pelo <see cref="CharacterSaver"/> (decisão 7 do plano
/// técnico), inclusive o inventário inteiro.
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
    IReadOnlyList<EquipmentEntry> Equipment)
{
    /// <summary>Igualdade pelo conteúdo, inclusive o das entradas do inventário e do equipamento (em ordem).</summary>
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
        && Equipment.SequenceEqual(other.Equipment);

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
            .Append(", Equipment = [").AppendJoin(", ", Equipment).Append(']');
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
}
