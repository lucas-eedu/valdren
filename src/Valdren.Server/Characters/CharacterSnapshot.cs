namespace Valdren.Server.Characters;

/// <summary>
/// Cópia imutável do estado salvo de um personagem, tirada na thread do ciclo
/// e gravada fora dela pelo <see cref="CharacterSaver"/> (decisão 7 do plano
/// técnico).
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
public sealed record CharacterSnapshot(
    long CharacterId,
    string ZoneId,
    int X,
    int Y,
    int Level,
    long Experience,
    int CurrentHp,
    int CurrentMp,
    DateTimeOffset TakenAt);

/// <summary>
/// Quem recebe as cópias tiradas no ciclo. <see cref="Submit"/> nunca espera
/// o banco: só entrega a cópia para ser gravada fora do ciclo.
/// </summary>
public interface ICharacterSnapshotSink
{
    /// <summary>Entrega a cópia para gravação e retorna na hora.</summary>
    void Submit(CharacterSnapshot snapshot);
}
