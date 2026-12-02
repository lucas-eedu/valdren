using Microsoft.EntityFrameworkCore;
using Valdren.Shared;

namespace Valdren.Server.Persistence;

/// <summary>
/// Contexto do EF Core do banco do Valdren (PostgreSQL, provedor Npgsql).
/// Tabelas: contas (<see cref="Accounts"/>). Os personagens entram depois.
/// </summary>
/// <remarks>
/// Regras de uso (decisão 7 do plano do primeiro entregável):
/// <list type="bullet">
/// <item>O banco nunca é chamado na thread do ciclo (<c>FixedTickLoop</c>/<c>GameStep</c>);
/// o salvamento roda fora dele, com uma cópia do estado.</item>
/// <item>Cada operação abre um <see cref="ValdrenDbContext"/> curto, criado pela
/// fábrica de <see cref="DatabaseSetup"/>, e o descarta ao terminar; o contexto não
/// é guardado nem compartilhado entre threads.</item>
/// <item>O esquema muda só por migrações do EF Core, sem SQL escrito à mão.</item>
/// </list>
/// </remarks>
public sealed class ValdrenDbContext : DbContext
{
    /// <summary>Cria o contexto com as opções montadas em <see cref="DatabaseSetup"/>.</summary>
    public ValdrenDbContext(DbContextOptions<ValdrenDbContext> options)
        : base(options)
    {
    }

    /// <summary>Contas de jogador.</summary>
    public DbSet<Account> Accounts => Set<Account>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var account = modelBuilder.Entity<Account>();
        account.HasKey(a => a.Id);
        account.Property(a => a.Id).UseIdentityByDefaultColumn();
        account.Property(a => a.Username).HasMaxLength(AccountRules.UsernameMaxLength).IsRequired();
        account.Property(a => a.NormalizedUsername).HasMaxLength(AccountRules.UsernameMaxLength).IsRequired();
        account.Property(a => a.PasswordHash).IsRequired();
        account.Property(a => a.CreatedAt).IsRequired();

        // Unicidade sem diferença de caixa pelo usuário normalizado, sem citext.
        account.HasIndex(a => a.NormalizedUsername).IsUnique();
    }
}
