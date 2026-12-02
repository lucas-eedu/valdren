using System.Diagnostics.CodeAnalysis;
using Valdren.Server.World;

namespace Valdren.Server.Characters;

/// <summary>
/// Dados de um personagem dentro do jogo que não ficam na zona: id no banco,
/// nome, classe, nível e experiência. A zona e o tile ficam no <see cref="GameWorld"/>.
/// </summary>
/// <param name="CharacterId">Id do personagem no banco.</param>
/// <param name="Name">Nome.</param>
/// <param name="ClassId">Id da classe.</param>
/// <param name="Level">Nível.</param>
/// <param name="Experience">Experiência.</param>
public sealed record OnlineCharacter(long CharacterId, string Name, string ClassId, int Level, long Experience);

/// <summary>
/// Personagens dentro do jogo, por sessão, e montagem das cópias
/// (<see cref="CharacterSnapshot"/>) com a posição do <see cref="GameWorld"/>.
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo, sem trava.</remarks>
public sealed class OnlineCharacters
{
    private readonly Dictionary<long, OnlineCharacter> _bySession = new();

    /// <summary>Quantidade de personagens dentro do jogo.</summary>
    public int Count => _bySession.Count;

    /// <summary>Sessões com personagem dentro do jogo (sem ordem garantida).</summary>
    public IEnumerable<long> Sessions => _bySession.Keys;

    /// <summary>Registra o personagem da sessão; substitui o que houver.</summary>
    public void Add(long sessionId, OnlineCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        _bySession[sessionId] = character;
    }

    /// <summary>Tira a sessão da tabela.</summary>
    /// <returns><c>false</c> se a sessão não tinha personagem.</returns>
    public bool Remove(long sessionId) => _bySession.Remove(sessionId);

    /// <summary>Lê o personagem da sessão.</summary>
    public bool TryGet(long sessionId, [NotNullWhen(true)] out OnlineCharacter? character) =>
        _bySession.TryGetValue(sessionId, out character);

    /// <summary>
    /// Monta a cópia do personagem da sessão, com a zona e o tile atuais no mundo.
    /// </summary>
    /// <returns><c>null</c> se a sessão não tem personagem ou não está em nenhuma zona.</returns>
    public CharacterSnapshot? Snapshot(long sessionId, GameWorld world, DateTimeOffset takenAt)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (!_bySession.TryGetValue(sessionId, out var character)
            || !world.TryGetZoneOf(sessionId, out var zone)
            || !zone.TryGetEntity(sessionId, out var entity))
        {
            return null;
        }

        return new CharacterSnapshot(
            character.CharacterId,
            zone.ZoneId,
            entity.X,
            entity.Y,
            character.Level,
            character.Experience,
            takenAt);
    }

    /// <summary>Monta a cópia de todos os personagens dentro do jogo.</summary>
    public List<CharacterSnapshot> SnapshotAll(GameWorld world, DateTimeOffset takenAt)
    {
        ArgumentNullException.ThrowIfNull(world);

        var snapshots = new List<CharacterSnapshot>(_bySession.Count);
        foreach (var sessionId in _bySession.Keys)
        {
            if (Snapshot(sessionId, world, takenAt) is { } snapshot)
            {
                snapshots.Add(snapshot);
            }
        }

        return snapshots;
    }
}
