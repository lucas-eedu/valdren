using Valdren.Shared.Appearance;

namespace Valdren.Server.Persistence;

/// <summary>
/// Personagem de uma conta: nome único no servidor, classe, nível,
/// experiência, a posição salva (zona e tile) e a aparência.
/// </summary>
public sealed class Character
{
    /// <summary>Id do personagem, gerado pelo banco (identidade).</summary>
    public long Id { get; set; }

    /// <summary>Conta dona do personagem (chave estrangeira para <see cref="Account"/>).</summary>
    public long AccountId { get; set; }

    /// <summary>Nome como o jogador digitou ao criar o personagem.</summary>
    public required string Name { get; set; }

    /// <summary>
    /// Nome em maiúsculas (<c>CharacterNameRules.Normalize</c>), com índice
    /// único: é ele que garante a unicidade sem diferença de caixa.
    /// </summary>
    public required string NormalizedName { get; set; }

    /// <summary>Id da classe (de <c>data/classes.json</c>).</summary>
    public required string ClassId { get; set; }

    /// <summary>Nível.</summary>
    public int Level { get; set; }

    /// <summary>
    /// Experiência dentro do nível atual, de 0 até a experiência para o
    /// próximo nível menos 1 (ver <c>docs/tecnico/progressao.md</c>).
    /// </summary>
    public long Experience { get; set; }

    /// <summary>Id da zona salva.</summary>
    public required string ZoneId { get; set; }

    /// <summary>Coluna do tile salvo.</summary>
    public int X { get; set; }

    /// <summary>Fileira do tile salvo.</summary>
    public int Y { get; set; }

    /// <summary>
    /// Vida atual salva. Nulo só em personagens criados antes desta coluna:
    /// entram com a vida cheia.
    /// </summary>
    public int? CurrentHp { get; set; }

    /// <summary>
    /// Mana atual salva. Nulo só em personagens criados antes desta coluna:
    /// entram com a mana cheia.
    /// </summary>
    public int? CurrentMp { get; set; }

    /// <summary>
    /// Id do gênero (de <c>data/appearance.json</c>), escolhido na criação e
    /// fixo depois dela. Personagens anteriores à coluna recebem o padrão de
    /// <see cref="CharacterLookDefaults"/> na migração.
    /// </summary>
    public string GenderId { get; set; } = CharacterLookDefaults.GenderId;

    /// <summary>Id do tom de pele, fixo depois da criação.</summary>
    public string SkinToneId { get; set; } = CharacterLookDefaults.SkinToneId;

    /// <summary>Id do penteado, fixo depois da criação.</summary>
    public string HairstyleId { get; set; } = CharacterLookDefaults.HairstyleId;

    /// <summary>Id da cor do cabelo, fixo depois da criação.</summary>
    public string HairColorId { get; set; } = CharacterLookDefaults.HairColorId;

    /// <summary>
    /// Karma (ver <c>docs/tecnico/pvp.md</c>), de 0 até o teto; 0 é sem
    /// karma. Personagens anteriores à coluna entram com 0.
    /// </summary>
    public int Karma { get; set; }

    /// <summary>Momento da criação, em UTC.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Último acesso (entrada no mundo ou gravação), em UTC.</summary>
    public DateTimeOffset LastSeenAt { get; set; }
}
