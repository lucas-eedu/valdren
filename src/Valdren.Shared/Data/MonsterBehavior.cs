namespace Valdren.Shared.Data;

/// <summary>
/// Comportamento do monstro diante do jogador. No JSON fica em português:
/// <c>passivo</c>, <c>defensivo</c> e <c>agressivo</c>.
/// </summary>
public enum MonsterBehavior
{
    /// <summary>Não ataca (<c>passivo</c>).</summary>
    Passive,

    /// <summary>Ataca se for atacado (<c>defensivo</c>).</summary>
    Defensive,

    /// <summary>Ataca quem chega perto (<c>agressivo</c>).</summary>
    Aggressive,
}
