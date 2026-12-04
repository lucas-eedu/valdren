using Microsoft.EntityFrameworkCore;
using Valdren.Server.Accounts;
using Valdren.Server.Characters;
using Valdren.Server.Persistence;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Items;

namespace Valdren.Tests.Persistence;

/// <summary>
/// Gravação conjunta da troca (#236) num PostgreSQL real (Testcontainers):
/// as cópias dos dois personagens numa única transação, inclusive inventário
/// e barra de ação; personagem inexistente e erro no meio não deixam nada
/// gravado; e várias trocas entre pares, com cópias individuais em paralelo
/// pelo <see cref="CharacterSaver"/>, sem duplicar nem perder item.
/// </summary>
[Collection("Postgres")]
public sealed class TradePersistenceTests
{
    private const string Tonic = "tonico-de-cicatriz";
    private const string Sword = "espada-de-desbravador";
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 16, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _postgres;

    public TradePersistenceTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    private async Task<IDbContextFactory<ValdrenDbContext>> MigratedFactoryAsync()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));
        return DatabaseSetup.CreateFactory(connectionString);
    }

    /// <summary>Cria uma conta e os personagens (DK nível 1 na Vila de Tharn); devolve os ids, na ordem.</summary>
    private static async Task<long[]> AddCharactersAsync(IDbContextFactory<ValdrenDbContext> factory, params string[] names)
    {
        var account = new Account
        {
            Username = "conta_troca",
            NormalizedUsername = "CONTA_TROCA",
            PasswordHash = "$argon2id$v=19$m=1024,t=1,p=1$c2FsdHNhbHRzYWx0$aGFzaGhhc2hoYXNoaGFzaA",
            CreatedAt = Now,
        };
        Assert.True(await new EfAccountRepository(factory).TryAddAsync(account, CancellationToken.None));

        var repository = new EfCharacterRepository(factory);
        var ids = new List<long>();
        foreach (var name in names)
        {
            var character = new Character
            {
                AccountId = account.Id,
                Name = name,
                NormalizedName = name.ToUpperInvariant(),
                ClassId = "dk",
                Level = 1,
                ZoneId = "vila-de-tharn",
                X = 1,
                Y = 1,
                CurrentHp = 120,
                CurrentMp = 30,
                CreatedAt = Now,
                LastSeenAt = Now,
            };
            Assert.True(await repository.TryAddAsync(character, [], [], [], CancellationToken.None));
            ids.Add(character.Id);
        }

        return ids.ToArray();
    }

    private static CharacterSnapshot Snapshot(
        long id, int x, InventoryEntry[] inventory, ActionBarEntry[]? actionBar = null, int level = 1) =>
        new(id, "vila-de-tharn", x, 2, level, 0, 100, 20, Now.AddSeconds(x), inventory, [], ActionBar: actionBar);

    [Fact]
    public async Task SaveSnapshots_SavesBothInOneTransaction_WithInventoryAndActionBar()
    {
        var factory = await MigratedFactoryAsync();
        var ids = await AddCharactersAsync(factory, "Ana", "Brann");
        var repository = new EfCharacterRepository(factory);
        Assert.True(await repository.SaveSnapshotsAsync(
            [Snapshot(ids[0], 3, [new(0, Tonic, 5)]), Snapshot(ids[1], 4, [new(0, Sword, 1)])], CancellationToken.None));

        // Depois da troca: os tônicos e a espada mudaram de dono; a barra vai junto.
        ActionBarEntry[] bar = [new(3, ActionBarSlotKind.Item, Tonic, true)];
        Assert.True(await repository.SaveSnapshotsAsync(
            [
                Snapshot(ids[1], 6, [new(0, Tonic, 3)], bar),
                Snapshot(ids[0], 5, [new(0, Tonic, 2), new(1, Sword, 1)]),
            ],
            CancellationToken.None));

        Assert.Equal([new InventoryEntry(0, Tonic, 2), new InventoryEntry(1, Sword, 1)], await repository.LoadInventoryAsync(ids[0], CancellationToken.None));
        Assert.Equal([new InventoryEntry(0, Tonic, 3)], await repository.LoadInventoryAsync(ids[1], CancellationToken.None));
        Assert.Equal(bar, await repository.LoadActionBarAsync(ids[1], CancellationToken.None));
        Assert.Empty(await repository.LoadActionBarAsync(ids[0], CancellationToken.None));

        await using var context = await factory.CreateDbContextAsync();
        var saved = await context.Characters.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
        Assert.Equal(new[] { 5, 6 }, saved.Select(c => c.X));
    }

    [Fact]
    public async Task SaveSnapshots_WithAMissingCharacter_ReturnsFalse_AndSavesNothing()
    {
        var factory = await MigratedFactoryAsync();
        var ids = await AddCharactersAsync(factory, "Ana");
        var repository = new EfCharacterRepository(factory);
        Assert.True(await repository.SaveSnapshotAsync(Snapshot(ids[0], 3, [new(0, Tonic, 5)]), CancellationToken.None));

        // O inexistente tem id maior: a Ana é gravada primeiro na transação, e o rollback a desfaz.
        Assert.False(await repository.SaveSnapshotsAsync(
            [Snapshot(ids[0], 9, [new(0, Sword, 1)], level: 7), Snapshot(ids[0] + 1000, 9, [new(0, Tonic, 5)])],
            CancellationToken.None));

        Assert.Equal([new InventoryEntry(0, Tonic, 5)], await repository.LoadInventoryAsync(ids[0], CancellationToken.None));
        await using var context = await factory.CreateDbContextAsync();
        var ana = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == ids[0]);
        Assert.Equal((1, 3), (ana.Level, ana.X));
        Assert.Equal(1, await context.CharacterItems.CountAsync());
    }

    [Fact]
    public async Task SaveSnapshots_ErrorInTheMiddle_ChangesNeither()
    {
        var factory = await MigratedFactoryAsync();
        var ids = await AddCharactersAsync(factory, "Ana", "Brann");
        var repository = new EfCharacterRepository(factory);
        Assert.True(await repository.SaveSnapshotsAsync(
            [Snapshot(ids[0], 3, [new(0, Tonic, 5)]), Snapshot(ids[1], 4, [new(0, Sword, 1)])], CancellationToken.None));

        // A segunda cópia tem duas entradas no mesmo espaço: viola a chave depois de a primeira já ter sido gravada.
        await Assert.ThrowsAnyAsync<Exception>(() => repository.SaveSnapshotsAsync(
            [
                Snapshot(ids[0], 8, [new(0, Tonic, 2), new(1, Sword, 1)]),
                Snapshot(ids[1], 8, [new(0, Tonic, 2), new(0, Tonic, 1)]),
            ],
            CancellationToken.None));

        Assert.Equal([new InventoryEntry(0, Tonic, 5)], await repository.LoadInventoryAsync(ids[0], CancellationToken.None));
        Assert.Equal([new InventoryEntry(0, Sword, 1)], await repository.LoadInventoryAsync(ids[1], CancellationToken.None));
        await using var context = await factory.CreateDbContextAsync();
        Assert.Equal(new[] { 3, 4 }, await context.Characters.AsNoTracking().OrderBy(c => c.Id).Select(c => c.X).ToListAsync());
    }

    [Fact]
    public async Task ManyTradesBetweenPairs_WithParallelSingleCopies_NeitherDuplicateNorLoseItems()
    {
        var factory = await MigratedFactoryAsync();
        var ids = await AddCharactersAsync(factory, "Ana", "Brann", "Carla", "Duda");
        var repository = new EfCharacterRepository(factory);
        var saver = new CharacterSaver(repository, TextWriter.Null, groupRetryDelay: TimeSpan.Zero);

        // Estado "em memória" de cada personagem: quantos tônicos tem. Começam com 20 cada (80 no total).
        var tonics = ids.ToDictionary(id => id, _ => 20);
        var gate = new object();
        var seq = 0;
        var last = new Dictionary<long, int>();
        (int, int)[] pairs = [(0, 1), (2, 3), (0, 2), (1, 3), (0, 3), (1, 2)];

        // Pilhas de até 50 (a pilha máxima do tônico), em espaços seguidos.
        CharacterSnapshot Copy(long id, int x) =>
            Snapshot(
                id,
                x,
                Enumerable.Range(0, (tonics[id] + 49) / 50)
                    .Select(slot => new InventoryEntry(slot, Tonic, Math.Min(50, tonics[id] - (slot * 50))))
                    .ToArray());

        lock (gate)
        {
            foreach (var id in ids)
            {
                var x = ++seq;
                saver.Submit(Copy(id, x));
                last[id] = x;
            }
        }

        // Várias threads: trocas (o que dá passa ao outro, gravação conjunta) e
        // salvamentos individuais dos mesmos personagens, como o ciclo faria.
        await Task.WhenAll(Enumerable.Range(0, 4).Select(worker => Task.Run(() =>
        {
            for (var i = 0; i < 25; i++)
            {
                lock (gate)
                {
                    var x = ++seq;
                    if ((i + worker) % 2 == 0)
                    {
                        var (ai, bi) = pairs[(i + worker) % pairs.Length];
                        var (a, b) = (ids[ai], ids[bi]);
                        var amount = Math.Min(tonics[a], 1 + (i % 3));
                        tonics[a] -= amount;
                        tonics[b] += amount;
                        saver.SubmitTogether([Copy(a, x), Copy(b, x)]);
                        last[a] = x;
                        last[b] = x;
                    }
                    else
                    {
                        var id = ids[(i + worker) % ids.Length];
                        saver.Submit(Copy(id, x));
                        last[id] = x;
                    }
                }
            }
        })));

        Assert.Equal(0, await saver.FlushAsync(TimeSpan.FromSeconds(60)));

        var total = 0;
        await using var context = await factory.CreateDbContextAsync();
        foreach (var id in ids)
        {
            var saved = await context.Characters.AsNoTracking().SingleAsync(c => c.Id == id);
            Assert.Equal(last[id], saved.X);
            var inventory = await repository.LoadInventoryAsync(id, CancellationToken.None);
            var count = inventory.Sum(e => e.Quantity);
            Assert.Equal(tonics[id], count);
            total += count;
        }

        Assert.Equal(80, total);
        Assert.Equal(0, saver.FailedCount);
    }
}
