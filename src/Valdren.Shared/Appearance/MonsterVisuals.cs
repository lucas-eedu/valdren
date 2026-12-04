using Valdren.Shared.Combat;
using Valdren.Shared.Data;

namespace Valdren.Shared.Appearance;

/// <summary>Como o monstro é desenhado.</summary>
public enum MonsterVisualKind
{
    /// <summary>Círculo de cor sólida (reserva, sem aparência ou sem arte).</summary>
    Circle,

    /// <summary>Boneco em camadas LPC.</summary>
    Layered,

    /// <summary>Criatura em folha própria.</summary>
    Creature,
}

/// <summary>
/// O desenho escolhido para um monstro: o tipo e, conforme ele, a montagem
/// do boneco ou a folha da criatura.
/// </summary>
/// <param name="Kind">Tipo do desenho.</param>
/// <param name="Composition">Boneco montado, só em <see cref="MonsterVisualKind.Layered"/>.</param>
/// <param name="Creature">Folha da criatura, só em <see cref="MonsterVisualKind.Creature"/>.</param>
public sealed record MonsterVisual(MonsterVisualKind Kind, CharacterComposition? Composition, CreatureSheet? Creature)
{
    /// <summary>O círculo de reserva.</summary>
    public static MonsterVisual Circle { get; } = new(MonsterVisualKind.Circle, null, null);
}

/// <summary>
/// Decisões puras de desenho do monstro (#271): qual desenho usar, a
/// animação do ataque e o golpe a distância. O cliente só desenha. Valores
/// provisórios em <c>docs/design/2026-12-04-valores-provisorios-sprites-dos-monstros.md</c>.
/// </summary>
public static class MonsterVisuals
{
    /// <summary>
    /// O desenho do monstro: <see cref="MonsterVisualKind.Layered"/> com a
    /// montagem de <see cref="MonsterLayers.Compose"/>,
    /// <see cref="MonsterVisualKind.Creature"/> com a folha de
    /// <see cref="CreatureSheets"/>, ou o círculo quando o monstro é nulo, não
    /// tem <c>appearance</c>, a montagem sai nula ou a criatura é desconhecida.
    /// </summary>
    /// <param name="monster">Monstro dos dados, ou <c>null</c>.</param>
    public static MonsterVisual Resolve(MonsterData? monster)
    {
        if (monster?.Appearance is not { } appearance)
        {
            return MonsterVisual.Circle;
        }

        if (appearance.IsCreature)
        {
            return CreatureSheets.TryGet(appearance.Creature, out var sheet)
                ? new MonsterVisual(MonsterVisualKind.Creature, null, sheet)
                : MonsterVisual.Circle;
        }

        return MonsterLayers.Compose(appearance) is { } composition
            ? new MonsterVisual(MonsterVisualKind.Layered, composition, null)
            : MonsterVisual.Circle;
    }

    /// <summary>
    /// Animação do ataque básico e da skill do monstro em camadas: o
    /// <c>attack</c> da aparência; sem ele (criatura ou sem aparência),
    /// <see cref="CharacterAnimation.Slash"/>.
    /// </summary>
    /// <param name="monster">Monstro dos dados.</param>
    public static CharacterAnimation AttackAnimation(MonsterData monster)
    {
        ArgumentNullException.ThrowIfNull(monster);
        return monster.Appearance?.Attack ?? CharacterAnimation.Slash;
    }

    /// <summary>
    /// Golpe do ataque básico do monstro a 2 tiles ou mais (#229): ataque
    /// básico mágico dá <see cref="ProjectileKind.Magic"/>; senão, ataque em
    /// camadas com <see cref="CharacterAnimation.Shoot"/> ou
    /// <see cref="CharacterAnimation.Thrust"/> dá
    /// <see cref="ProjectileKind.Pierce"/>; o resto (inclusive criatura,
    /// monstro sem aparência e monstro nulo) dá <see cref="ProjectileKind.Impact"/>.
    /// </summary>
    /// <param name="monster">Monstro dos dados, ou <c>null</c>.</param>
    public static ProjectileKind ProjectileFor(MonsterData? monster)
    {
        if (monster is null)
        {
            return ProjectileKind.Impact;
        }

        if (monster.BasicAttack == AttackType.Magic)
        {
            return ProjectileKind.Magic;
        }

        return monster.Appearance is { IsLayered: true, Attack: CharacterAnimation.Shoot or CharacterAnimation.Thrust }
            ? ProjectileKind.Pierce
            : ProjectileKind.Impact;
    }
}
