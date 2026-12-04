using Valdren.Shared.Appearance;
using Valdren.Shared.Data;

namespace Valdren.Shared.Combat;

/// <summary>
/// Regras do golpe que viaja até o alvo (#229). PROVISÓRIO: tipos, cores,
/// formas e velocidade decididos por delegação, a revisar pelo Lucas (ver
/// <c>docs/design/2026-12-04-valores-provisorios-combate-a-distancia.md</c>).
/// Como em <see cref="AttackAnimations"/>, o ataque básico depende só da
/// arma, porque o cliente não sabe a classe dos outros jogadores.
/// </summary>
public static class ProjectileRules
{
    /// <summary>Velocidade do projétil, em pixels por segundo (PROVISÓRIO).</summary>
    public const float SpeedPixelsPerSecond = 600f;

    /// <summary>Duração mínima da viagem, em milissegundos (PROVISÓRIO).</summary>
    public const int MinTravelMs = 60;

    /// <summary>Duração máxima da viagem, em milissegundos (PROVISÓRIO).</summary>
    public const int MaxTravelMs = 350;

    /// <summary>Cor do corte, aço claro <c>#e8eef8</c> (RGB, PROVISÓRIO).</summary>
    public const uint SlashColor = 0xE8EEF8;

    /// <summary>Cor da perfuração, palha <c>#f0d890</c> (RGB, PROVISÓRIO).</summary>
    public const uint PierceColor = 0xF0D890;

    /// <summary>Cor do impacto, laranja <c>#e09050</c> (RGB, PROVISÓRIO).</summary>
    public const uint ImpactColor = 0xE09050;

    /// <summary>Cor da magia, azul <c>#8fb8ff</c> (RGB, PROVISÓRIO).</summary>
    public const uint MagicColor = 0x8FB8FF;

    /// <summary>Raio do arco de corte, em pixels (PROVISÓRIO).</summary>
    public const float SlashRadius = 10f;

    /// <summary>Abertura do arco de corte, em graus (PROVISÓRIO).</summary>
    public const float SlashArcDegrees = 90f;

    /// <summary>Comprimento do traço da perfuração, em pixels (PROVISÓRIO).</summary>
    public const float PierceLength = 12f;

    /// <summary>Raio do anel de impacto, em pixels (PROVISÓRIO).</summary>
    public const float ImpactRadius = 6f;

    /// <summary>Raio do orbe de magia, em pixels (PROVISÓRIO).</summary>
    public const float MagicRadius = 4f;

    /// <summary>
    /// Projétil do ataque básico pela arma: espada dá corte; lança e arco,
    /// perfuração; maça, impacto; cajado ou cetro, magia; sem arma, impacto.
    /// </summary>
    /// <param name="weapon">Tipo da arma equipada, ou <c>null</c>.</param>
    public static ProjectileKind ForBasicAttack(WeaponKind? weapon) => weapon switch
    {
        WeaponKind.Sword => ProjectileKind.Slash,
        WeaponKind.Spear or WeaponKind.Bow => ProjectileKind.Pierce,
        WeaponKind.Staff => ProjectileKind.Magic,
        _ => ProjectileKind.Impact,
    };

    /// <summary>
    /// Projétil do ataque básico pela peça da arma; <c>null</c> ou peça que
    /// não é arma conta como sem arma.
    /// </summary>
    /// <param name="weapon">Peça na mão principal, ou <c>null</c>.</param>
    public static ProjectileKind ForBasicAttack(LpcPiece? weapon) =>
        ForBasicAttack(weapon is { Kind: LpcPieceKind.Weapon } ? weapon.Weapon : null);

    /// <summary>
    /// Projétil de uma skill: se o primeiro efeito de dano é mágico, ou se a
    /// skill não tem efeito de dano (só debuff), magia; se é físico, o tipo
    /// da arma do lançador, com cajado virando impacto; lançador sem arma
    /// (monstro), impacto.
    /// </summary>
    /// <param name="skill">A skill usada.</param>
    /// <param name="weapon">Tipo da arma do lançador, ou <c>null</c>.</param>
    public static ProjectileKind ForSkill(SkillData skill, WeaponKind? weapon)
    {
        ArgumentNullException.ThrowIfNull(skill);
        var damage = skill.Effects.FirstOrDefault(e => e.Type == SkillEffectType.Damage);
        if (damage is null || damage.AttackType == AttackType.Magic)
        {
            return ProjectileKind.Magic;
        }

        return weapon switch
        {
            null or WeaponKind.Staff => ProjectileKind.Impact,
            _ => ForBasicAttack(weapon),
        };
    }

    /// <summary>
    /// Duração da viagem pela distância, na velocidade
    /// <see cref="SpeedPixelsPerSecond"/>, entre <see cref="MinTravelMs"/> e
    /// <see cref="MaxTravelMs"/>.
    /// </summary>
    /// <param name="distancePixels">Distância da origem ao destino, em pixels.</param>
    public static int TravelMs(float distancePixels)
    {
        if (float.IsNaN(distancePixels) || distancePixels <= 0)
        {
            return MinTravelMs;
        }

        var ms = distancePixels / SpeedPixelsPerSecond * 1000f;
        return ms >= MaxTravelMs ? MaxTravelMs : Math.Max(MinTravelMs, (int)MathF.Round(ms));
    }

    /// <summary>Cor RGB (<c>0xRRGGBB</c>) do tipo de projétil.</summary>
    /// <param name="kind">Tipo do projétil.</param>
    public static uint ColorOf(ProjectileKind kind) => kind switch
    {
        ProjectileKind.Slash => SlashColor,
        ProjectileKind.Pierce => PierceColor,
        ProjectileKind.Impact => ImpactColor,
        _ => MagicColor,
    };
}
