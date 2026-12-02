using Valdren.Server.Persistence;

namespace Valdren.Server.Characters;

/// <summary>
/// Acesso aos personagens no banco. Nunca chamado na thread do ciclo.
/// </summary>
public interface ICharacterRepository
{
    /// <summary>Personagens da conta, na ordem de criação (id crescente).</summary>
    Task<IReadOnlyList<Character>> ListByAccountAsync(long accountId, CancellationToken cancellationToken);

    /// <summary>Quantidade de personagens da conta.</summary>
    Task<int> CountByAccountAsync(long accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Grava o personagem novo e preenche o <see cref="Character.Id"/>.
    /// </summary>
    /// <returns><c>false</c> se o nome normalizado já existe (índice único).</returns>
    Task<bool> TryAddAsync(Character character, CancellationToken cancellationToken);

    /// <summary>Acha o personagem da conta pelo nome normalizado.</summary>
    /// <returns><c>null</c> se não existe ou é de outra conta.</returns>
    Task<Character?> FindByAccountAndNormalizedNameAsync(
        long accountId, string normalizedName, CancellationToken cancellationToken);

    /// <summary>
    /// Grava a cópia: zona, tile, nível, experiência, vida e mana atuais e último acesso
    /// (<see cref="CharacterSnapshot.TakenAt"/>), pelo id.
    /// </summary>
    /// <returns><c>false</c> se o personagem não existe.</returns>
    Task<bool> SaveSnapshotAsync(CharacterSnapshot snapshot, CancellationToken cancellationToken);

    /// <summary>Marca o último acesso do personagem.</summary>
    Task MarkLastSeenAsync(long characterId, DateTimeOffset at, CancellationToken cancellationToken);
}
