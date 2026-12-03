using Valdren.Shared.Combat;
using Valdren.Shared.Data;

namespace Valdren.Server.World;

/// <summary>
/// Ponto de monstro resolvido contra os dados do jogo: tile, monstro, nível,
/// quantidade e raio, mais os membros vivos e os reaparecimentos marcados.
/// Serve ao surgimento, ao reaparecimento e ao grupo (os membros do mesmo
/// ponto entram em combate juntos).
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo, sem trava.</remarks>
public sealed class MonsterSpawnPoint
{
    private readonly List<int> _members = [];
    private readonly List<TimeSpan> _respawns = [];

    /// <summary>Cria o ponto resolvido.</summary>
    /// <param name="x">Coluna do tile do ponto.</param>
    /// <param name="y">Fileira do tile do ponto.</param>
    /// <param name="monster">Monstro do ponto.</param>
    /// <param name="level">Nível dos monstros.</param>
    /// <param name="quantity">Quantos monstros o ponto mantém (pelo menos 1).</param>
    /// <param name="radius">Raio de surgimento, em tiles (pelo menos 0).</param>
    /// <param name="skills">
    /// Skills do monstro já resolvidas nos dados, na ordem da lista
    /// <c>skills</c> do monstro; nulo é nenhuma.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException">Nível, quantidade ou raio fora do mínimo.</exception>
    public MonsterSpawnPoint(
        int x, int y, MonsterData monster, int level, int quantity, int radius, IReadOnlyList<SkillData>? skills = null)
    {
        ArgumentNullException.ThrowIfNull(monster);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(radius);

        X = x;
        Y = y;
        Monster = monster;
        Level = level;
        Quantity = quantity;
        Radius = radius;
        Skills = skills ?? [];
    }

    /// <summary>
    /// Ponto de chamado de chefe (ver <c>docs/tecnico/chefes.md</c>): os
    /// monstros dele são ajudantes, surgem perto do chefe e nunca reaparecem
    /// (<see cref="MemberDied"/> não marca reaparecimento). O tile do ponto é
    /// o do ponto do chefe. Fica fora de <see cref="Zone.SpawnPoints"/>.
    /// </summary>
    public bool IsSummon { get; init; }

    /// <summary>Skills que a IA dos monstros do ponto usa, na ordem de preferência.</summary>
    public IReadOnlyList<SkillData> Skills { get; }

    /// <summary>Coluna do tile do ponto.</summary>
    public int X { get; }

    /// <summary>Fileira do tile do ponto.</summary>
    public int Y { get; }

    /// <summary>Monstro do ponto.</summary>
    public MonsterData Monster { get; }

    /// <summary>Nível dos monstros do ponto.</summary>
    public int Level { get; }

    /// <summary>Quantos monstros o ponto mantém.</summary>
    public int Quantity { get; }

    /// <summary>Raio de surgimento, em tiles (Chebyshev).</summary>
    public int Radius { get; }

    /// <summary>Ids das entidades vivas do ponto, na ordem de surgimento.</summary>
    public IReadOnlyList<int> Members => _members;

    /// <summary>Instantes marcados para os reaparecimentos, na ordem das mortes.</summary>
    public IReadOnlyList<TimeSpan> PendingRespawns => _respawns;

    /// <summary>Registra um membro vivo.</summary>
    public void AddMember(int entityId) => _members.Add(entityId);

    /// <summary>Tira um membro que sumiu sem morrer (ajudante de chefe), sem marcar reaparecimento.</summary>
    /// <returns><c>false</c> se ele não era membro.</returns>
    public bool RemoveMember(int entityId) => _members.Remove(entityId);

    /// <summary>
    /// Tira um membro (morto) e marca o reaparecimento; em ponto de chamado
    /// (<see cref="IsSummon"/>), só tira.
    /// </summary>
    /// <param name="entityId">Id do membro.</param>
    /// <param name="respawnAt">Instante do reaparecimento.</param>
    public void MemberDied(int entityId, TimeSpan respawnAt)
    {
        if (_members.Remove(entityId) && !IsSummon)
        {
            _respawns.Add(respawnAt);
        }
    }

    /// <summary>
    /// Tira e conta os reaparecimentos vencidos (instante ≤ <paramref name="now"/>).
    /// </summary>
    /// <returns>Quantos monstros precisam reaparecer agora.</returns>
    public int TakeDueRespawns(TimeSpan now) => _respawns.RemoveAll(at => at <= now);

    /// <summary>
    /// Tiles candidatos ao surgimento: a no máximo <see cref="Radius"/>
    /// (Chebyshev) do ponto, aceitos pelo predicado (livres e fora de saída),
    /// de cima para baixo e da esquerda para a direita. O próprio ponto conta.
    /// </summary>
    /// <param name="isFree">Se um tile serve para o monstro.</param>
    public List<(int X, int Y)> CandidateTiles(Func<int, int, bool> isFree)
    {
        ArgumentNullException.ThrowIfNull(isFree);

        var tiles = new List<(int X, int Y)>();
        for (var ty = Y - Radius; ty <= Y + Radius; ty++)
        {
            for (var tx = X - Radius; tx <= X + Radius; tx++)
            {
                if (isFree(tx, ty))
                {
                    tiles.Add((tx, ty));
                }
            }
        }

        return tiles;
    }

    /// <summary>Sorteia um tile de surgimento entre os candidatos.</summary>
    /// <param name="isFree">Se um tile serve para o monstro.</param>
    /// <param name="random">Sorteio.</param>
    /// <param name="tile">Tile sorteado.</param>
    /// <returns><c>false</c> se nenhum tile no raio serve.</returns>
    public bool TryPickTile(Func<int, int, bool> isFree, ICombatRandom random, out (int X, int Y) tile)
    {
        ArgumentNullException.ThrowIfNull(random);

        var tiles = CandidateTiles(isFree);
        if (tiles.Count == 0)
        {
            tile = default;
            return false;
        }

        tile = tiles[Math.Clamp(random.Next(0, tiles.Count), 0, tiles.Count - 1)];
        return true;
    }
}
