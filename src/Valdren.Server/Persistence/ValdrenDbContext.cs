using Microsoft.EntityFrameworkCore;
using Valdren.Shared;
using Valdren.Shared.Appearance;

namespace Valdren.Server.Persistence;

/// <summary>
/// Contexto do EF Core do banco do Valdren (PostgreSQL, provedor Npgsql).
/// Tabelas: contas (<see cref="Accounts"/>), personagens (<see cref="Characters"/>)
/// os itens do inventário de cada personagem (<see cref="CharacterItems"/>),
/// os itens equipados de cada personagem (<see cref="CharacterEquipment"/>),
/// as skills aprendidas de cada personagem (<see cref="CharacterSkills"/>) e
/// as missões ativas e concluídas (<see cref="CharacterQuests"/> e
/// <see cref="CharacterCompletedQuests"/>) e a barra de ação
/// (<see cref="CharacterActionBar"/>).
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

    /// <summary>Personagens das contas.</summary>
    public DbSet<Character> Characters => Set<Character>();

    /// <summary>Itens do inventário dos personagens, um por espaço ocupado.</summary>
    public DbSet<CharacterItem> CharacterItems => Set<CharacterItem>();

    /// <summary>Itens equipados dos personagens, um por espaço de equipamento ocupado.</summary>
    public DbSet<CharacterEquipment> CharacterEquipment => Set<CharacterEquipment>();

    /// <summary>Skills aprendidas pelos personagens, uma linha por skill.</summary>
    public DbSet<CharacterSkill> CharacterSkills => Set<CharacterSkill>();

    /// <summary>Missões ativas dos personagens, com o progresso, uma linha por missão.</summary>
    public DbSet<CharacterQuest> CharacterQuests => Set<CharacterQuest>();

    /// <summary>Missões concluídas dos personagens, uma linha por missão.</summary>
    public DbSet<CharacterCompletedQuest> CharacterCompletedQuests => Set<CharacterCompletedQuest>();

    /// <summary>Espaços ocupados da barra de ação dos personagens, uma linha por espaço.</summary>
    public DbSet<CharacterActionBarSlot> CharacterActionBar => Set<CharacterActionBarSlot>();

    /// <summary>
    /// Tamanho máximo da coluna do id da skill ou do item da barra de ação.
    /// PROVISÓRIO: igual ao <see cref="ItemIdMaxLength"/> e ao
    /// <see cref="SkillIdMaxLength"/> (ver <c>docs/tecnico/banco.md</c>).
    /// </summary>
    public const int ActionBarRefIdMaxLength = 64;

    /// <summary>
    /// Tamanho máximo da coluna do id da missão. PROVISÓRIO: igual ao
    /// <see cref="ItemIdMaxLength"/> (ver <c>docs/tecnico/banco.md</c>).
    /// </summary>
    public const int QuestIdMaxLength = 64;

    /// <summary>
    /// Tamanho máximo da coluna do id da skill. PROVISÓRIO: igual ao
    /// <see cref="ItemIdMaxLength"/>, cobre os ids de skill com folga (ver
    /// <c>docs/tecnico/banco.md</c>).
    /// </summary>
    public const int SkillIdMaxLength = 64;

    /// <summary>
    /// Tamanho máximo da coluna do id do item. PROVISÓRIO: igual ao
    /// <see cref="ZoneIdMaxLength"/>, cobre os ids de item com folga (ver
    /// <c>docs/tecnico/personagens.md</c>).
    /// </summary>
    public const int ItemIdMaxLength = 64;

    /// <summary>
    /// Tamanho máximo da coluna da classe. PROVISÓRIO: cobre os ids atuais
    /// com folga (ver <c>docs/tecnico/personagens.md</c>).
    /// </summary>
    public const int ClassIdMaxLength = 16;

    /// <summary>
    /// Tamanho máximo da coluna da zona. PROVISÓRIO: cobre os ids de zona
    /// atuais com folga (ver <c>docs/tecnico/personagens.md</c>).
    /// </summary>
    public const int ZoneIdMaxLength = 64;

    /// <summary>
    /// Tamanho máximo das colunas de aparência (gênero, pele, penteado e cor
    /// do cabelo). PROVISÓRIO: igual ao <see cref="ItemIdMaxLength"/> (ver
    /// <c>docs/tecnico/banco.md</c>).
    /// </summary>
    public const int AppearanceIdMaxLength = 64;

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

        var character = modelBuilder.Entity<Character>();
        character.HasKey(c => c.Id);
        character.Property(c => c.Id).UseIdentityByDefaultColumn();
        character.Property(c => c.Name).HasMaxLength(CharacterNameRules.MaxLength).IsRequired();
        character.Property(c => c.NormalizedName).HasMaxLength(CharacterNameRules.MaxLength).IsRequired();
        character.Property(c => c.ClassId).HasMaxLength(ClassIdMaxLength).IsRequired();
        character.Property(c => c.ZoneId).HasMaxLength(ZoneIdMaxLength).IsRequired();

        // Aparência: ids de data/appearance.json; os personagens anteriores às
        // colunas recebem o padrão na própria migração.
        character.Property(c => c.GenderId).HasMaxLength(AppearanceIdMaxLength).IsRequired()
            .HasDefaultValue(CharacterLookDefaults.GenderId);
        character.Property(c => c.SkinToneId).HasMaxLength(AppearanceIdMaxLength).IsRequired()
            .HasDefaultValue(CharacterLookDefaults.SkinToneId);
        character.Property(c => c.HairstyleId).HasMaxLength(AppearanceIdMaxLength).IsRequired()
            .HasDefaultValue(CharacterLookDefaults.HairstyleId);
        character.Property(c => c.HairColorId).HasMaxLength(AppearanceIdMaxLength).IsRequired()
            .HasDefaultValue(CharacterLookDefaults.HairColorId);
        character.Property(c => c.CreatedAt).IsRequired();
        character.Property(c => c.LastSeenAt).IsRequired();

        // Nome único no servidor inteiro, sem diferença de caixa, pelo nome normalizado.
        character.HasIndex(c => c.NormalizedName).IsUnique();
        character.HasIndex(c => c.AccountId);

        // Apagar uma conta não apaga os personagens em cascata.
        character.HasOne<Account>()
            .WithMany()
            .HasForeignKey(c => c.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        var characterItem = modelBuilder.Entity<CharacterItem>();
        characterItem.HasKey(i => new { i.CharacterId, i.Slot });
        characterItem.Property(i => i.ItemId).HasMaxLength(ItemIdMaxLength).IsRequired();

        // O item não existe sem o personagem: apagar o personagem apaga o inventário.
        characterItem.HasOne<Character>()
            .WithMany()
            .HasForeignKey(i => i.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);

        var characterEquipment = modelBuilder.Entity<CharacterEquipment>();
        characterEquipment.HasKey(e => new { e.CharacterId, e.Slot });
        characterEquipment.Property(e => e.ItemId).HasMaxLength(ItemIdMaxLength).IsRequired();

        // O equipamento não existe sem o personagem: apagar o personagem apaga o equipamento.
        characterEquipment.HasOne<Character>()
            .WithMany()
            .HasForeignKey(e => e.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);

        var characterSkill = modelBuilder.Entity<CharacterSkill>();
        characterSkill.HasKey(s => new { s.CharacterId, s.SkillId });
        characterSkill.Property(s => s.SkillId).HasMaxLength(SkillIdMaxLength).IsRequired();

        // A skill aprendida não existe sem o personagem: apagar o personagem apaga as skills.
        characterSkill.HasOne<Character>()
            .WithMany()
            .HasForeignKey(s => s.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);

        var characterQuest = modelBuilder.Entity<CharacterQuest>();
        characterQuest.HasKey(q => new { q.CharacterId, q.QuestId });
        characterQuest.Property(q => q.QuestId).HasMaxLength(QuestIdMaxLength).IsRequired();
        characterQuest.Property(q => q.Progress).IsRequired();

        // A missão ativa não existe sem o personagem: apagar o personagem apaga as missões.
        characterQuest.HasOne<Character>()
            .WithMany()
            .HasForeignKey(q => q.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);

        var completedQuest = modelBuilder.Entity<CharacterCompletedQuest>();
        completedQuest.HasKey(q => new { q.CharacterId, q.QuestId });
        completedQuest.Property(q => q.QuestId).HasMaxLength(QuestIdMaxLength).IsRequired();

        // A missão concluída também sai em cascata com o personagem.
        completedQuest.HasOne<Character>()
            .WithMany()
            .HasForeignKey(q => q.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);

        var actionBar = modelBuilder.Entity<CharacterActionBarSlot>();
        actionBar.ToTable("CharacterActionBar");
        actionBar.HasKey(b => new { b.CharacterId, b.Slot });
        actionBar.Property(b => b.RefId).HasMaxLength(ActionBarRefIdMaxLength).IsRequired();

        // A barra não existe sem o personagem: apagar o personagem apaga a barra.
        actionBar.HasOne<Character>()
            .WithMany()
            .HasForeignKey(b => b.CharacterId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
