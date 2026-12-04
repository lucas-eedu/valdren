using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Valdren.Server.Network;
using Valdren.Server.Persistence;
using Valdren.Shared.Appearance;

namespace Valdren.Tests.Persistence;

/// <summary>Migrações do EF Core aplicadas num PostgreSQL real (Testcontainers).</summary>
[Collection("Postgres")]
public sealed class MigrationTests
{
    private readonly PostgresFixture _postgres;

    public MigrationTests(PostgresFixture postgres)
    {
        _postgres = postgres;
    }

    [Fact]
    public async Task TryMigrate_EmptyDatabase_AppliesAllMigrations()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        var error = new StringWriter();

        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, error, CancellationToken.None));
        Assert.Equal(string.Empty, error.ToString());

        await using var context = await DatabaseSetup.CreateFactory(connectionString).CreateDbContextAsync();
        var known = context.Database.GetMigrations().ToList();
        var applied = (await context.Database.GetAppliedMigrationsAsync()).ToList();
        var pending = await context.Database.GetPendingMigrationsAsync();

        Assert.Contains(known, id => id.EndsWith("_InitialCreate", StringComparison.Ordinal));
        Assert.Equal(known, applied);
        Assert.Empty(pending);

        // A migração da vida e da mana vem depois da dos personagens, a dos
        // itens do inventário depois da vida e da mana, a do equipamento
        // depois da dos itens, a das skills aprendidas depois da do
        // equipamento, a das missões depois da das skills, a da aparência
        // depois da das missões, a da barra de ação (#233) depois da aparência,
        // e a do karma (#238) é a última.
        Assert.Equal(KarmaMigration, known[^1]);
        Assert.Equal(ActionBarMigration, known[^2]);
        Assert.Equal(AppearanceMigration, known[^3]);
        Assert.True(known.IndexOf(QuestsMigration) < known.IndexOf(AppearanceMigration));
        Assert.True(
            known.IndexOf("20261202180000_AddCharacterSkills") < known.IndexOf("20261202190000_AddCharacterQuests"));
        Assert.True(
            known.IndexOf("20261202140000_AddCharacters") < known.IndexOf("20261202150000_AddCharacterVitals"));
        Assert.True(
            known.IndexOf("20261202150000_AddCharacterVitals") < known.IndexOf("20261202160000_AddCharacterItems"));
        Assert.True(
            known.IndexOf("20261202160000_AddCharacterItems") < known.IndexOf("20261202170000_AddCharacterEquipment"));
        Assert.True(
            known.IndexOf("20261202170000_AddCharacterEquipment") < known.IndexOf("20261202180000_AddCharacterSkills"));
    }

    private const string QuestsMigration = "20261202190000_AddCharacterQuests";
    private const string AppearanceMigration = "20261203041014_AddCharacterAppearance";
    private const string ActionBarMigration = "20261204120000_AddCharacterActionBar";
    private const string KarmaMigration = "20261204180000_AddCharacterKarma";

    [Fact]
    public async Task KarmaMigration_ColumnIsNotNullIntegerWithDefaultZero_AndOldCharacterGetsZero()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        var factory = DatabaseSetup.CreateFactory(connectionString);

        // Banco só até a barra de ação, com um personagem de antes do karma.
        await using (var context = await factory.CreateDbContextAsync())
        {
            await context.GetService<IMigrator>().MigrateAsync(ActionBarMigration);
        }

        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync();
            await using var insert = connection.CreateCommand();
            insert.CommandText =
                "INSERT INTO \"Accounts\" (\"Username\", \"NormalizedUsername\", \"PasswordHash\", \"CreatedAt\") " +
                "VALUES ('velha', 'VELHA', 'hash', now());" +
                "INSERT INTO \"Characters\" (\"AccountId\", \"Name\", \"NormalizedName\", \"ClassId\", \"Level\", " +
                "\"Experience\", \"ZoneId\", \"X\", \"Y\", \"CreatedAt\", \"LastSeenAt\") " +
                "SELECT \"Id\", 'Velho', 'VELHO', 'dk', 3, 0, 'vila-de-tharn', 1, 2, now(), now() FROM \"Accounts\";";
            await insert.ExecuteNonQueryAsync();
        }

        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));

        await using (var context = await factory.CreateDbContextAsync())
        {
            var old = await context.Characters.AsNoTracking().SingleAsync(c => c.NormalizedName == "VELHO");
            Assert.Equal(0, old.Karma);
        }

        await using var check = new NpgsqlConnection(connectionString);
        await check.OpenAsync();
        Assert.Contains(("Karma", "int4", (int?)null, "NO"), await ColumnsAsync(check, "Characters"));

        const string defaultSql =
            "SELECT column_default FROM information_schema.columns WHERE table_name = 'Characters' AND column_name = @name";
        Assert.Equal("0", await ScalarAsync(check, defaultSql, "Karma"));
    }

    [Fact]
    public async Task TryMigrate_CharacterActionBarHasTheKeyColumnsAndCascade()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        Assert.Equal(
            new (string, string, int?, string)[]
            {
                ("AutoUse", "bool", null, "NO"),
                ("CharacterId", "int8", null, "NO"),
                ("Kind", "int2", null, "NO"),
                ("RefId", "varchar", 64, "NO"),
                ("Slot", "int4", null, "NO"),
            },
            await ColumnsAsync(connection, "CharacterActionBar"));

        const string deleteRule =
            "SELECT rc.delete_rule FROM information_schema.referential_constraints rc WHERE rc.constraint_name = @name";
        Assert.Equal("CASCADE", await ScalarAsync(connection, deleteRule, "FK_CharacterActionBar_Characters_CharacterId"));

        const string keyColumns =
            "SELECT string_agg(k.column_name, ',' ORDER BY k.ordinal_position) " +
            "FROM information_schema.key_column_usage k WHERE k.constraint_name = @name";
        Assert.Equal("CharacterId,Slot", await ScalarAsync(connection, keyColumns, "PK_CharacterActionBar"));
    }

    [Fact]
    public async Task AppearanceMigration_OldCharacterGetsTheDefaultLook()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        var factory = DatabaseSetup.CreateFactory(connectionString);

        // Banco só até a migração das missões, com um personagem de antes da aparência.
        await using (var context = await factory.CreateDbContextAsync())
        {
            await context.GetService<IMigrator>().MigrateAsync(QuestsMigration);
            Assert.Equal(QuestsMigration, (await context.Database.GetAppliedMigrationsAsync()).Last());
        }

        await using (var connection = new NpgsqlConnection(connectionString))
        {
            await connection.OpenAsync();
            await using var insert = connection.CreateCommand();
            insert.CommandText =
                "INSERT INTO \"Accounts\" (\"Username\", \"NormalizedUsername\", \"PasswordHash\", \"CreatedAt\") " +
                "VALUES ('velha', 'VELHA', 'hash', now());" +
                "INSERT INTO \"Characters\" (\"AccountId\", \"Name\", \"NormalizedName\", \"ClassId\", \"Level\", " +
                "\"Experience\", \"ZoneId\", \"X\", \"Y\", \"CreatedAt\", \"LastSeenAt\") " +
                "SELECT \"Id\", 'Velho', 'VELHO', 'dk', 3, 0, 'vila-de-tharn', 1, 2, now(), now() FROM \"Accounts\";";
            await insert.ExecuteNonQueryAsync();
        }

        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));

        await using (var context = await factory.CreateDbContextAsync())
        {
            var old = await context.Characters.AsNoTracking().SingleAsync(c => c.NormalizedName == "VELHO");
            Assert.Equal(
                (CharacterLookDefaults.GenderId, CharacterLookDefaults.SkinToneId, CharacterLookDefaults.HairstyleId, CharacterLookDefaults.HairColorId),
                (old.GenderId, old.SkinToneId, old.HairstyleId, old.HairColorId));
        }

        // As quatro colunas são NOT NULL, varchar(64).
        await using var check = new NpgsqlConnection(connectionString);
        await check.OpenAsync();
        var columns = (await ColumnsAsync(check, "Characters"))
            .Where(c => c.Item1 is "GenderId" or "SkinToneId" or "HairstyleId" or "HairColorId")
            .ToArray();
        Assert.Equal(
            new (string, string, int?, string)[]
            {
                ("GenderId", "varchar", 64, "NO"),
                ("HairColorId", "varchar", 64, "NO"),
                ("HairstyleId", "varchar", 64, "NO"),
                ("SkinToneId", "varchar", 64, "NO"),
            },
            columns);
    }

    [Fact]
    public async Task TryMigrate_CharacterSkillsHaveTheKeyColumnsAndCascade()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT column_name, data_type, character_maximum_length, is_nullable FROM information_schema.columns " +
            "WHERE table_name = 'CharacterSkills' ORDER BY column_name";
        var columns = new List<(string, string, int?, string)>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                columns.Add((
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? null : reader.GetInt32(2),
                    reader.GetString(3)));
            }
        }

        Assert.Equal(
            new (string, string, int?, string)[]
            {
                ("CharacterId", "bigint", null, "NO"),
                ("SkillId", "character varying", 64, "NO"),
            },
            columns);

        await using var fk = connection.CreateCommand();
        fk.CommandText =
            "SELECT rc.delete_rule FROM information_schema.referential_constraints rc " +
            "WHERE rc.constraint_name = 'FK_CharacterSkills_Characters_CharacterId'";
        Assert.Equal("CASCADE", (string?)await fk.ExecuteScalarAsync());

        await using var pk = connection.CreateCommand();
        pk.CommandText =
            "SELECT string_agg(k.column_name, ',' ORDER BY k.ordinal_position) " +
            "FROM information_schema.key_column_usage k " +
            "WHERE k.constraint_name = 'PK_CharacterSkills'";
        Assert.Equal("CharacterId,SkillId", (string?)await pk.ExecuteScalarAsync());
    }

    private static async Task<List<(string, string, int?, string)>> ColumnsAsync(NpgsqlConnection connection, string table)
    {
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT column_name, udt_name, character_maximum_length, is_nullable FROM information_schema.columns " +
            "WHERE table_name = @table ORDER BY column_name";
        command.Parameters.AddWithValue("table", table);
        var columns = new List<(string, string, int?, string)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add((
                reader.GetString(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetInt32(2),
                reader.GetString(3)));
        }

        return columns;
    }

    private static async Task<string?> ScalarAsync(NpgsqlConnection connection, string sql, string name)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("name", name);
        return (string?)await command.ExecuteScalarAsync();
    }

    [Fact]
    public async Task TryMigrate_QuestTablesHaveTheKeyColumnsAndCascade()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        Assert.Equal(
            new (string, string, int?, string)[]
            {
                ("CharacterId", "int8", null, "NO"),
                ("Progress", "_int4", null, "NO"),
                ("QuestId", "varchar", 64, "NO"),
            },
            await ColumnsAsync(connection, "CharacterQuests"));
        Assert.Equal(
            new (string, string, int?, string)[]
            {
                ("CharacterId", "int8", null, "NO"),
                ("QuestId", "varchar", 64, "NO"),
            },
            await ColumnsAsync(connection, "CharacterCompletedQuests"));

        const string deleteRule =
            "SELECT rc.delete_rule FROM information_schema.referential_constraints rc WHERE rc.constraint_name = @name";
        Assert.Equal("CASCADE", await ScalarAsync(connection, deleteRule, "FK_CharacterQuests_Characters_CharacterId"));
        Assert.Equal(
            "CASCADE", await ScalarAsync(connection, deleteRule, "FK_CharacterCompletedQuests_Characters_CharacterId"));

        const string keyColumns =
            "SELECT string_agg(k.column_name, ',' ORDER BY k.ordinal_position) " +
            "FROM information_schema.key_column_usage k WHERE k.constraint_name = @name";
        Assert.Equal("CharacterId,QuestId", await ScalarAsync(connection, keyColumns, "PK_CharacterQuests"));
        Assert.Equal("CharacterId,QuestId", await ScalarAsync(connection, keyColumns, "PK_CharacterCompletedQuests"));
    }

    [Fact]
    public async Task TryMigrate_CharactersHaveNullableIntegerHpAndMp()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT column_name, data_type, is_nullable FROM information_schema.columns " +
            "WHERE table_name = 'Characters' AND column_name IN ('CurrentHp', 'CurrentMp') ORDER BY column_name";
        var columns = new List<(string, string, string)>();
        await using (var reader = await command.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                columns.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        Assert.Equal(
            new[] { ("CurrentHp", "integer", "YES"), ("CurrentMp", "integer", "YES") },
            columns);
    }

    [Fact]
    public async Task TryMigrate_AppliedTwice_KeepsHistory()
    {
        var connectionString = await _postgres.CreateDatabaseAsync();

        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, new StringWriter(), CancellationToken.None));
        var firstApplied = await AppliedAsync(connectionString);
        var firstCount = await HistoryCountAsync(connectionString);

        var error = new StringWriter();
        Assert.True(await DatabaseSetup.TryMigrateAsync(connectionString, error, CancellationToken.None));

        Assert.Equal(string.Empty, error.ToString());
        Assert.Equal(firstApplied, await AppliedAsync(connectionString));
        Assert.Equal(firstCount, await HistoryCountAsync(connectionString));
        Assert.Equal(firstApplied.Count, firstCount);
    }

    private static async Task<List<string>> AppliedAsync(string connectionString)
    {
        await using var context = await DatabaseSetup.CreateFactory(connectionString).CreateDbContextAsync();
        return (await context.Database.GetAppliedMigrationsAsync()).ToList();
    }

    private static async Task<long> HistoryCountAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM \"__EFMigrationsHistory\"";
        return (long)(await command.ExecuteScalarAsync())!;
    }
}

/// <summary>Falha de conexão ao subir, sem container.</summary>
public sealed class DatabaseSetupTests
{
    [Fact]
    public async Task TryMigrate_NoDatabase_FailsWithComposeHintAndWithoutPassword()
    {
        var connectionString = new NpgsqlConnectionStringBuilder(ServerOptions.DefaultDatabaseConnectionString)
        {
            Port = 1,
            Timeout = 3,
        }.ConnectionString;
        var error = new StringWriter();

        Assert.False(await DatabaseSetup.TryMigrateAsync(connectionString, error, CancellationToken.None));

        var message = error.ToString();
        Assert.Contains("docker compose up -d", message);
        Assert.Contains("porta 1", message);
        Assert.Contains("banco valdren", message);
        Assert.DoesNotContain("valdren_dev", message);
    }

    [Fact]
    public void DescribeConnection_OmitsPassword()
    {
        var description = DatabaseSetup.DescribeConnection(ServerOptions.DefaultDatabaseConnectionString);

        Assert.Equal("host 127.0.0.1, porta 5432, banco valdren", description);
    }
}
