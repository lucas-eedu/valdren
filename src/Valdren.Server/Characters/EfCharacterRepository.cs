using Microsoft.EntityFrameworkCore;
using Npgsql;
using Valdren.Server.Persistence;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Quests;

namespace Valdren.Server.Characters;

/// <summary>
/// Repositório de personagens com EF Core: cada operação abre um
/// <see cref="ValdrenDbContext"/> curto pela fábrica e o descarta ao terminar.
/// </summary>
public sealed class EfCharacterRepository : ICharacterRepository
{
    private readonly IDbContextFactory<ValdrenDbContext> _factory;

    /// <summary>Cria o repositório com a fábrica de <see cref="DatabaseSetup.CreateFactory"/>.</summary>
    public EfCharacterRepository(IDbContextFactory<ValdrenDbContext> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Character>> ListByAccountAsync(long accountId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        return await context.Characters
            .AsNoTracking()
            .Where(c => c.AccountId == accountId)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> CountByAccountAsync(long accountId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        return await context.Characters.CountAsync(c => c.AccountId == accountId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> TryAddAsync(
        Character character,
        IReadOnlyList<EquipmentEntry> equipment,
        IReadOnlyList<QuestProgressEntry> activeQuests,
        IReadOnlyList<string> learnedSkills,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(equipment);
        ArgumentNullException.ThrowIfNull(activeQuests);
        ArgumentNullException.ThrowIfNull(learnedSkills);

        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        // Uma transação para o personagem, o equipamento inicial, as missões
        // ativas iniciais e as skills iniciais: sem o CommitAsync, o descarte
        // da transação desfaz tudo.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        context.Characters.Add(character);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Duas criações do mesmo nome ao mesmo tempo: o índice único decide.
            return false;
        }

        context.CharacterEquipment.AddRange(equipment.Select(e => new CharacterEquipment
        {
            CharacterId = character.Id,
            Slot = (int)e.Slot,
            ItemId = e.ItemId,
        }));
        context.CharacterQuests.AddRange(activeQuests
            .DistinctBy(q => q.QuestId, StringComparer.Ordinal)
            .Select(q => new CharacterQuest
            {
                CharacterId = character.Id,
                QuestId = q.QuestId,
                Progress = q.Progress.ToArray(),
            }));
        context.CharacterSkills.AddRange(learnedSkills
            .Distinct(StringComparer.Ordinal)
            .Select(id => new CharacterSkill
            {
                CharacterId = character.Id,
                SkillId = id,
            }));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <inheritdoc />
    public async Task<Character?> FindByAccountAndNormalizedNameAsync(
        long accountId, string normalizedName, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(normalizedName);

        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        return await context.Characters
            .AsNoTracking()
            .SingleOrDefaultAsync(
                c => c.AccountId == accountId && c.NormalizedName == normalizedName,
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> SaveSnapshotAsync(CharacterSnapshot snapshot, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        // Uma transação para o personagem, o inventário, o equipamento, as
        // skills e as missões: sem o CommitAsync, o descarte da transação desfaz tudo
        // (inclusive quando uma exceção sobe).
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (!await WriteSnapshotAsync(context, snapshot, cancellationToken))
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <inheritdoc />
    public async Task<bool> SaveSnapshotsAsync(
        IReadOnlyList<CharacterSnapshot> snapshots, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        if (snapshots.Any(s => s is null))
        {
            throw new ArgumentException("Cópia nula na gravação conjunta.", nameof(snapshots));
        }

        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        // Uma transação para todos; a ordem crescente de id evita impasse entre
        // duas gravações conjuntas com os mesmos personagens.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        foreach (var snapshot in snapshots.OrderBy(s => s.CharacterId))
        {
            if (!await WriteSnapshotAsync(context, snapshot, cancellationToken))
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    /// <summary>
    /// Grava uma cópia no contexto já em transação: o personagem (com o karma) e as tabelas
    /// filhas (inventário, equipamento, skills, missões ativas e concluídas e
    /// barra de ação), trocadas inteiras. Não confirma a transação.
    /// </summary>
    /// <returns><c>false</c> se o personagem não existe (nada desta cópia é gravado).</returns>
    private static async Task<bool> WriteSnapshotAsync(
        ValdrenDbContext context, CharacterSnapshot snapshot, CancellationToken cancellationToken)
    {
        var updated = await context.Characters
            .Where(c => c.Id == snapshot.CharacterId)
            .ExecuteUpdateAsync(
                set => set
                    .SetProperty(c => c.ZoneId, snapshot.ZoneId)
                    .SetProperty(c => c.X, snapshot.X)
                    .SetProperty(c => c.Y, snapshot.Y)
                    .SetProperty(c => c.Level, snapshot.Level)
                    .SetProperty(c => c.Experience, snapshot.Experience)
                    .SetProperty(c => c.CurrentHp, snapshot.CurrentHp)
                    .SetProperty(c => c.CurrentMp, snapshot.CurrentMp)
                    .SetProperty(c => c.Karma, snapshot.Karma)
                    .SetProperty(c => c.LastSeenAt, snapshot.TakenAt),
                cancellationToken);
        if (updated == 0)
        {
            return false;
        }

        // O inventário inteiro é trocado: as linhas que saíram da cópia somem.
        await context.CharacterItems
            .Where(i => i.CharacterId == snapshot.CharacterId)
            .ExecuteDeleteAsync(cancellationToken);
        context.CharacterItems.AddRange(snapshot.Inventory.Select(e => new CharacterItem
        {
            CharacterId = snapshot.CharacterId,
            Slot = e.Slot,
            ItemId = e.ItemId,
            Quantity = e.Quantity,
        }));

        // O equipamento também é trocado inteiro, na mesma transação.
        await context.CharacterEquipment
            .Where(e => e.CharacterId == snapshot.CharacterId)
            .ExecuteDeleteAsync(cancellationToken);
        context.CharacterEquipment.AddRange(snapshot.Equipment.Select(e => new CharacterEquipment
        {
            CharacterId = snapshot.CharacterId,
            Slot = (int)e.Slot,
            ItemId = e.ItemId,
        }));

        // As skills aprendidas também são trocadas inteiras, na mesma transação.
        await context.CharacterSkills
            .Where(s => s.CharacterId == snapshot.CharacterId)
            .ExecuteDeleteAsync(cancellationToken);
        context.CharacterSkills.AddRange(snapshot.LearnedSkillsOrEmpty
            .Distinct(StringComparer.Ordinal)
            .Select(id => new CharacterSkill
            {
                CharacterId = snapshot.CharacterId,
                SkillId = id,
            }));

        // As missões ativas e as concluídas também são trocadas inteiras, na mesma transação.
        await context.CharacterQuests
            .Where(q => q.CharacterId == snapshot.CharacterId)
            .ExecuteDeleteAsync(cancellationToken);
        context.CharacterQuests.AddRange(snapshot.ActiveQuestsOrEmpty
            .DistinctBy(q => q.QuestId, StringComparer.Ordinal)
            .Select(q => new CharacterQuest
            {
                CharacterId = snapshot.CharacterId,
                QuestId = q.QuestId,
                Progress = q.Progress.ToArray(),
            }));
        await context.CharacterCompletedQuests
            .Where(q => q.CharacterId == snapshot.CharacterId)
            .ExecuteDeleteAsync(cancellationToken);
        context.CharacterCompletedQuests.AddRange(snapshot.CompletedQuestsOrEmpty
            .Distinct(StringComparer.Ordinal)
            .Select(id => new CharacterCompletedQuest
            {
                CharacterId = snapshot.CharacterId,
                QuestId = id,
            }));

        // A barra de ação também é trocada inteira, na mesma transação.
        await context.CharacterActionBar
            .Where(b => b.CharacterId == snapshot.CharacterId)
            .ExecuteDeleteAsync(cancellationToken);
        context.CharacterActionBar.AddRange(snapshot.ActionBarOrEmpty
            .Where(e => !e.IsEmpty)
            .DistinctBy(e => e.Slot)
            .Select(e => new CharacterActionBarSlot
            {
                CharacterId = snapshot.CharacterId,
                Slot = e.Slot,
                Kind = (short)e.Kind,
                RefId = e.RefId,
                AutoUse = e.AutoUse,
            }));
        await context.SaveChangesAsync(cancellationToken);
        return true;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ActionBarEntry>> LoadActionBarAsync(long characterId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        var rows = await context.CharacterActionBar
            .AsNoTracking()
            .Where(b => b.CharacterId == characterId)
            .OrderBy(b => b.Slot)
            .Select(b => new { b.Slot, b.Kind, b.RefId, b.AutoUse })
            .ToListAsync(cancellationToken);

        // O tipo vai como está: o saneamento da entrada descarta o que não for do enum.
        return rows.Select(r => new ActionBarEntry(r.Slot, (ActionBarSlotKind)r.Kind, r.RefId, r.AutoUse)).ToArray();
    }

    /// <inheritdoc />
    public async Task<SavedQuests> LoadQuestsAsync(long characterId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        var active = await context.CharacterQuests
            .AsNoTracking()
            .Where(q => q.CharacterId == characterId)
            .Select(q => new { q.QuestId, q.Progress })
            .ToListAsync(cancellationToken);
        var completed = await context.CharacterCompletedQuests
            .AsNoTracking()
            .Where(q => q.CharacterId == characterId)
            .Select(q => q.QuestId)
            .ToListAsync(cancellationToken);

        // Ordem ordinal no C#: a ordenação do banco depende da collation.
        return new SavedQuests(
            active
                .OrderBy(q => q.QuestId, StringComparer.Ordinal)
                .Select(q => new QuestProgressEntry(q.QuestId, q.Progress))
                .ToArray(),
            completed.Order(StringComparer.Ordinal).ToArray());
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> LoadSkillsAsync(long characterId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        var ids = await context.CharacterSkills
            .AsNoTracking()
            .Where(s => s.CharacterId == characterId)
            .Select(s => s.SkillId)
            .ToListAsync(cancellationToken);

        // Ordem ordinal no C#: a ordenação do banco depende da collation.
        return ids.Order(StringComparer.Ordinal).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<InventoryEntry>> LoadInventoryAsync(long characterId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        return await context.CharacterItems
            .AsNoTracking()
            .Where(i => i.CharacterId == characterId)
            .OrderBy(i => i.Slot)
            .Select(i => new InventoryEntry(i.Slot, i.ItemId, i.Quantity))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EquipmentEntry>> LoadEquipmentAsync(long characterId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        var rows = await context.CharacterEquipment
            .AsNoTracking()
            .Where(e => e.CharacterId == characterId)
            .OrderBy(e => e.Slot)
            .Select(e => new { e.Slot, e.ItemId })
            .ToListAsync(cancellationToken);
        return rows.Select(r => new EquipmentEntry((EquipmentSlot)r.Slot, r.ItemId)).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<long, IReadOnlyList<EquipmentEntry>>> LoadEquipmentByAccountAsync(
        long accountId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        // Uma só consulta para a conta inteira: a listagem não faz uma
        // consulta por personagem.
        var rows = await context.CharacterEquipment
            .AsNoTracking()
            .Join(
                context.Characters.Where(c => c.AccountId == accountId),
                e => e.CharacterId,
                c => c.Id,
                (e, c) => new { e.CharacterId, e.Slot, e.ItemId })
            .OrderBy(r => r.CharacterId)
            .ThenBy(r => r.Slot)
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(r => r.CharacterId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<EquipmentEntry>)g
                    .Select(r => new EquipmentEntry((EquipmentSlot)r.Slot, r.ItemId))
                    .ToArray());
    }

    /// <inheritdoc />
    public async Task MarkLastSeenAsync(long characterId, DateTimeOffset at, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);
        await context.Characters
            .Where(c => c.Id == characterId)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.LastSeenAt, at), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> DeleteAsync(long characterId, CancellationToken cancellationToken)
    {
        await using var context = await _factory.CreateDbContextAsync(cancellationToken);

        // As linhas filhas (inventário, equipamento, skills, missões e barra) saem
        // pela cascata das chaves estrangeiras no banco (OnDelete Cascade).
        var deleted = await context.Characters
            .Where(c => c.Id == characterId)
            .ExecuteDeleteAsync(cancellationToken);
        return deleted > 0;
    }
}
