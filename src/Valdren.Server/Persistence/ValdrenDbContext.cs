using Microsoft.EntityFrameworkCore;

namespace Valdren.Server.Persistence;

/// <summary>
/// Contexto do EF Core do banco do Valdren (PostgreSQL, provedor Npgsql).
/// Ainda sem tabelas: elas entram com as contas e os personagens.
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
}
