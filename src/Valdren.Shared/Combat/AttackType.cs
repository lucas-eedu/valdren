namespace Valdren.Shared.Combat;

/// <summary>
/// Tipo do ataque básico de uma classe: define qual ataque do atacante e qual
/// defesa do alvo entram no <see cref="DamageCalculator"/>. Em
/// <c>data/classes.json</c> vem no campo <c>basicAttack</c>, como
/// <c>fisico</c> ou <c>magico</c>.
/// </summary>
public enum AttackType
{
    /// <summary>Ataque físico contra defesa física (<c>fisico</c>).</summary>
    Physical = 0,

    /// <summary>Ataque mágico contra defesa mágica (<c>magico</c>).</summary>
    Magic = 1,
}
