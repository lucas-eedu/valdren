namespace Valdren.Shared.Combat;

/// <summary>
/// Forma do golpe que viaja de quem ataca até o alvo, desenhada no cliente
/// (#229; ver <see cref="ProjectileRules"/>).
/// </summary>
public enum ProjectileKind
{
    /// <summary>Corte: arco de aço claro (espada).</summary>
    Slash,

    /// <summary>Perfuração: traço com ponta (arco e lança).</summary>
    Pierce,

    /// <summary>Impacto: anel (maça, escudo, sem arma).</summary>
    Impact,

    /// <summary>Magia: orbe com halo (cajado, cetro, dano mágico).</summary>
    Magic,
}
