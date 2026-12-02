namespace Valdren.Shared.Appearance;

/// <summary>
/// Animação de ataque básico e de skill pela arma equipada (PROVISÓRIO; ver
/// <c>docs/design/2026-12-02-valores-provisorios-boneco.md</c>). Depende só da
/// arma porque o cliente não sabe a classe dos outros jogadores: espada e
/// maça golpeiam; lança estoca; arco atira; cajado estoca no básico e faz
/// magia na skill; sem arma, golpe no básico e magia na skill.
/// </summary>
public static class AttackAnimations
{
    /// <summary>Animação pelo tipo de arma; <c>null</c> = sem arma.</summary>
    /// <param name="weapon">Tipo da arma equipada, ou <c>null</c>.</param>
    /// <param name="isSkill">Se é uma skill (senão, o ataque básico).</param>
    public static CharacterAnimation ForKind(WeaponKind? weapon, bool isSkill) => weapon switch
    {
        WeaponKind.Sword or WeaponKind.Mace => CharacterAnimation.Slash,
        WeaponKind.Spear => CharacterAnimation.Thrust,
        WeaponKind.Bow => CharacterAnimation.Shoot,
        WeaponKind.Staff => isSkill ? CharacterAnimation.Spellcast : CharacterAnimation.Thrust,
        _ => isSkill ? CharacterAnimation.Spellcast : CharacterAnimation.Slash,
    };

    /// <summary>
    /// Animação pela peça da arma; <c>null</c> ou peça que não é arma conta
    /// como sem arma.
    /// </summary>
    /// <param name="weapon">Peça na mão principal, ou <c>null</c>.</param>
    /// <param name="isSkill">Se é uma skill (senão, o ataque básico).</param>
    public static CharacterAnimation For(LpcPiece? weapon, bool isSkill) =>
        ForKind(weapon is { Kind: LpcPieceKind.Weapon } ? weapon.Weapon : null, isSkill);
}
